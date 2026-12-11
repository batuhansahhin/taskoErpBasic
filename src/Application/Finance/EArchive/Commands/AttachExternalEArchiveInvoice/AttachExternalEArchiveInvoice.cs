using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Finance.EArchive.Commands.AttachExternalEArchiveInvoice;

/// <summary>
/// Manuel fatura modu: fatura entegratör (veya GİB) portalında kesilir; fatura no ve PDF belgeye bağlanır. PDF rastgele
/// anahtarlı link ile açılır; aynı link vitrin müşterisine gösterilir ve pazaryerine bildirilebilir.
/// </summary>
[Authorize(Roles = RoleSets.Finance)]
public record AttachExternalEArchiveInvoiceCommand : IRequest<AttachedEArchiveInvoiceDto>
{
    public int DocumentId { get; init; }

    public string InvoiceNo { get; init; } = string.Empty;

    public DateOnly? InvoiceDate { get; init; }

    public string? Ettn { get; init; }

    public Stream? Pdf { get; init; }

    public long PdfLength { get; init; }
}

public record AttachedEArchiveInvoiceDto(int DocumentId, string InvoiceNo, string PdfUrl);

public partial class AttachExternalEArchiveInvoiceCommandValidator : AbstractValidator<AttachExternalEArchiveInvoiceCommand>
{
    public const long MaxPdfBytes = 5 * 1024 * 1024;

    public AttachExternalEArchiveInvoiceCommandValidator()
    {
        RuleFor(command => command.DocumentId).GreaterThan(0).WithMessage("Belge seçin.");
        RuleFor(command => command.InvoiceNo)
            .NotEmpty().WithMessage("Fatura no zorunludur.")
            .Must(value => InvoiceNoPattern().IsMatch(value?.Trim().ToUpperInvariant() ?? string.Empty))
            .WithMessage("Fatura no 16 karakter olmalı: 3 harf/rakam seri + 4 hane yıl + 9 hane sıra (örn. ABC2026000000001).");
        RuleFor(command => command.InvoiceDate).NotNull().WithMessage("Fatura tarihi zorunludur.");
        RuleFor(command => command.Ettn)
            .Must(value => Guid.TryParse(value, out _))
            .When(command => !string.IsNullOrWhiteSpace(command.Ettn))
            .WithMessage("ETTN geçerli bir UUID olmalı (örn. 8c1f…-…).");
        RuleFor(command => command.Pdf).NotNull().WithMessage("Fatura PDF dosyası zorunludur.");
        RuleFor(command => command.PdfLength)
            .GreaterThan(0).WithMessage("Fatura PDF dosyası zorunludur.")
            .LessThanOrEqualTo(MaxPdfBytes).WithMessage("PDF en fazla 5 MB olabilir.");
    }

    [GeneratedRegex("^[A-Z0-9]{3}20[0-9]{2}[0-9]{9}$")]
    private static partial Regex InvoiceNoPattern();
}

public class AttachExternalEArchiveInvoiceCommandHandler : IRequestHandler<AttachExternalEArchiveInvoiceCommand, AttachedEArchiveInvoiceDto>
{
    private static readonly byte[] PdfSignature = "%PDF-"u8.ToArray();

    private readonly IApplicationDbContext _context;
    private readonly IInvoiceFileStore _files;
    private readonly TimeProvider _timeProvider;

    public AttachExternalEArchiveInvoiceCommandHandler(IApplicationDbContext context, IInvoiceFileStore files, TimeProvider timeProvider)
    {
        _context = context;
        _files = files;
        _timeProvider = timeProvider;
    }

    public static string PdfUrl(string token) => $"/api/e-archive-invoices/pdf/{token}";

    public async Task<AttachedEArchiveInvoiceDto> Handle(AttachExternalEArchiveInvoiceCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var document = await _context.StockDocuments
            .SingleOrDefaultAsync(item => item.Id == request.DocumentId && item.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(request.DocumentId, document);
        if (document.IsInvoiced)
        {
            throw Invalid(nameof(request.DocumentId), $"{document.DocumentNo} zaten faturalandı.");
        }

        var eligible = await EArchiveDocuments.Eligible(_context, companyId).AnyAsync(item => item.Id == document.Id, cancellationToken);
        if (!eligible)
        {
            throw Invalid(nameof(request.DocumentId), $"{document.DocumentNo} e-arşiv havuzunda faturalanabilir bir belge değil.");
        }

        var invoiceNo = request.InvoiceNo.Trim().ToUpperInvariant();
        if (await _context.StockDocuments.AnyAsync(item => item.CompanyId == companyId && item.InvoiceNo == invoiceNo, cancellationToken))
        {
            throw Invalid(nameof(request.InvoiceNo), $"{invoiceNo} numaralı fatura başka bir belgeye bağlı.");
        }

        Guid? ettn = string.IsNullOrWhiteSpace(request.Ettn) ? null : Guid.Parse(request.Ettn);
        if (ettn is { } value && await _context.StockDocuments.AnyAsync(item => item.InvoiceEttn == value && item.Id != document.Id, cancellationToken))
        {
            throw Invalid(nameof(request.Ettn), "Bu ETTN başka bir faturaya ait.");
        }

        // Yalnız gerçek PDF kabul edilir: uzantıya değil dosyanın ilk baytlarına bakılır.
        var header = new byte[PdfSignature.Length];
        var read = await request.Pdf!.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);
        if (read < header.Length || !header.AsSpan().SequenceEqual(PdfSignature))
        {
            throw Invalid(nameof(request.Pdf), "Yalnız PDF dosyası yüklenebilir.");
        }

        var token = RandomNumberGenerator.GetHexString(64, lowercase: true);
        using (var content = new MemoryStream())
        {
            await content.WriteAsync(header, cancellationToken);
            await request.Pdf.CopyToAsync(content, cancellationToken);
            content.Position = 0;
            await _files.SaveAsync(companyId, token, content, cancellationToken);
        }

        document.IsInvoiced = true;
        document.InvoiceNo = invoiceNo;
        document.InvoiceDate = request.InvoiceDate;
        document.InvoiceEttn = ettn;
        document.InvoicePdfToken = token;
        document.InvoicePdfUrl = PdfUrl(token);
        document.EArchiveProvider = EArchiveProvider.Manual;
        document.InvoicedAt = _timeProvider.GetUtcNow();
        document.InvoiceError = null;
        document.InvoiceErrorAt = null;
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // Kayıt başarısızsa sahipsiz dosya bırakılmaz.
            await _files.DeleteAsync(companyId, token, CancellationToken.None);
            throw;
        }

        return new AttachedEArchiveInvoiceDto(document.Id, invoiceNo, document.InvoicePdfUrl);
    }

    private static ValidationException Invalid(string property, string message) =>
        new([new ValidationFailure(property, message)]);
}
