using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Finance.EArchive.Commands.IssueEArchiveInvoices;

[Authorize(Roles = RoleSets.Finance)]
public record IssueEArchiveInvoicesCommand : IRequest<IReadOnlyList<IssuedEArchiveInvoiceDto>>
{
    public EArchiveProvider Provider { get; init; }

    public List<int> DocumentIds { get; init; } = [];
}

public class IssuedEArchiveInvoiceDto
{
    public int DocumentId { get; init; }

    public string DocumentNo { get; init; } = string.Empty;

    /// <summary>Kesim başarılı mı; değilse <see cref="Error"/> nedeni verir ve belge "Hata" durumunda kalır.</summary>
    public bool Success { get; init; }

    public string InvoiceNo { get; init; } = string.Empty;

    public string? Error { get; init; }

    public Guid? Ettn { get; init; }

    public string? PdfUrl { get; init; }

    /// <summary>True when invoice number is a Development-only EA-DEMO-* placeholder.</summary>
    public bool IsDemo { get; init; }
}

public class IssueEArchiveInvoicesCommandValidator : AbstractValidator<IssueEArchiveInvoicesCommand>
{
    public IssueEArchiveInvoicesCommandValidator()
    {
        RuleFor(command => command.Provider).IsInEnum().WithMessage("E-arşiv sağlayıcısı seçin.");
        RuleFor(command => command.DocumentIds).NotEmpty().WithMessage("Faturalanacak belge seçin.");
    }
}

public class IssueEArchiveInvoicesCommandHandler : IRequestHandler<IssueEArchiveInvoicesCommand, IReadOnlyList<IssuedEArchiveInvoiceDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IEnumerable<IEArchiveInvoiceProvider> _providers;
    private readonly TimeProvider _timeProvider;
    private readonly ISecretProtector _secrets;
    private readonly IEArchiveProviderCatalog _catalog;

    public IssueEArchiveInvoicesCommandHandler(
        IApplicationDbContext context,
        IEnumerable<IEArchiveInvoiceProvider> providers,
        TimeProvider timeProvider,
        ISecretProtector secrets,
        IEArchiveProviderCatalog catalog)
    {
        _catalog = catalog;
        _secrets = secrets;
        _context = context;
        _providers = providers;
        _timeProvider = timeProvider;
    }

    public async Task<IReadOnlyList<IssuedEArchiveInvoiceDto>> Handle(IssueEArchiveInvoicesCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        if (!_catalog.Automatic.Contains(request.Provider))
        {
            throw Invalid(nameof(request.Provider), EArchiveDocuments.UnverifiedProvider);
        }

        var provider = _providers.SingleOrDefault(item => item.Provider == request.Provider)
            ?? throw Invalid(nameof(request.Provider), "E-arşiv sağlayıcısı yok.");
        var connection = await EArchiveDocuments.ConnectionAsync(_context, _secrets, companyId, request.Provider, cancellationToken);

        var ids = request.DocumentIds.Distinct().ToList();
        var documents = await _context.StockDocuments
            .Include(document => document.Lines)
            .ThenInclude(line => line.StockCard)
            .Where(document => document.CompanyId == companyId && ids.Contains(document.Id))
            .ToListAsync(cancellationToken);
        if (documents.Count != ids.Count)
        {
            throw Invalid(nameof(request.DocumentIds), "Belge bulunamadı.");
        }

        var eligible = await EArchiveDocuments.Eligible(_context, companyId)
            .Where(document => ids.Contains(document.Id))
            .Select(document => document.Id)
            .ToListAsync(cancellationToken);

        // Önce hepsi doğrulanır; sağlayıcıya yalnız geçerli bir istek gider.
        foreach (var document in documents)
        {
            if (document.IsInvoiced)
            {
                throw Invalid(nameof(request.DocumentIds), $"{document.DocumentNo} zaten faturalandı.");
            }

            if (!eligible.Contains(document.Id))
            {
                throw Invalid(nameof(request.DocumentIds), Reason(document));
            }
        }

        // Kısmi başarı: her belge ayrı kesilir. Hata veren belge "Hata" durumuna geçer, diğerleri devam eder.
        var results = new List<IssuedEArchiveInvoiceDto>();
        foreach (var document in documents.OrderBy(item => item.DocumentType == StockDocumentType.ReturnIn).ThenBy(item => item.Id))
        {
            var reference = document.SourceDocumentId is int sourceId && document.DocumentType == StockDocumentType.ReturnIn
                ? await _context.StockDocuments.AsNoTracking().Where(source => source.Id == sourceId).Select(source => source.InvoiceNo).SingleOrDefaultAsync(cancellationToken)
                : null;
            var details = await EArchiveDocuments.InvoiceDetailsAsync(_context, companyId, document, cancellationToken);
            if (details.Error is not null)
            {
                results.Add(await FailAsync(document, details.Error, cancellationToken));
                continue;
            }

            // ETTN sağlayıcıya gitmeden kaydedilir; zaman aşımından sonra yeniden denemede aynı numara gider.
            document.InvoiceEttn ??= Guid.NewGuid();
            await _context.SaveChangesAsync(cancellationToken);
            var draft = new EArchiveDraft(
                document.DocumentNo,
                document.DocumentType,
                document.DocumentDate,
                await EArchiveDocuments.CustomerNameAsync(_context, document, cancellationToken),
                decimal.Round(document.Lines.Sum(line => line.Quantity * line.UnitPrice), 2, MidpointRounding.AwayFromZero),
                document.Lines.Select(line => new EArchiveDraftLine(line.StockCard.Name, line.Quantity, line.UnitPrice)).ToList(),
                reference)
            {
                Ettn = document.InvoiceEttn.Value,
                ReceiverTaxNumber = details.ReceiverTaxNumber,
                InternetSale = details.InternetSale
            };

            EArchiveIssueResult result;
            try
            {
                result = await provider.IssueAsync(draft, connection, cancellationToken);
            }
            catch (InvalidOperationException ex)
            {
                results.Add(await FailAsync(document, ex.Message, cancellationToken));
                continue;
            }

            if (result.InvoiceNo.StartsWith("EA-DEMO-", StringComparison.OrdinalIgnoreCase))
            {
                // Demo numbers must never look like a sealed production invoice.
                results.Add(await FailAsync(document, "E-arşiv API anahtarı yok. Sağlayıcı anahtarını kaydedin (demo fatura numarası üretimi kapalı).", cancellationToken));
                continue;
            }

            document.IsInvoiced = true;
            document.InvoiceNo = result.InvoiceNo;
            document.InvoicePdfUrl = result.PdfUrl;
            document.EArchiveProvider = request.Provider;
            document.InvoicedAt = _timeProvider.GetUtcNow();
            document.InvoiceError = null;
            document.InvoiceErrorAt = null;
            // Tek fatura: kesilen her fatura hemen kaydedilir; sonraki belgede hata çıkarsa bu numara kaybolmaz.
            await _context.SaveChangesAsync(cancellationToken);
            results.Add(new IssuedEArchiveInvoiceDto
            {
                DocumentId = document.Id,
                DocumentNo = document.DocumentNo,
                Success = true,
                InvoiceNo = result.InvoiceNo,
                Ettn = document.InvoiceEttn,
                PdfUrl = result.PdfUrl
            });
        }

        return results;
    }

    private async Task<IssuedEArchiveInvoiceDto> FailAsync(StockDocument document, string error, CancellationToken cancellationToken)
    {
        document.InvoiceError = error.Length > 1000 ? error[..1000] : error;
        document.InvoiceErrorAt = _timeProvider.GetUtcNow();
        await _context.SaveChangesAsync(cancellationToken);
        return new IssuedEArchiveInvoiceDto
        {
            DocumentId = document.Id,
            DocumentNo = document.DocumentNo,
            Success = false,
            Error = document.InvoiceError,
            Ettn = document.InvoiceEttn
        };
    }

    private static string Reason(StockDocument document) => document.DocumentType switch
    {
        StockDocumentType.MarketplaceSale => $"{document.DocumentNo} kargolanmadan veya iptal edilmiş siparişte faturalanmaz.",
        StockDocumentType.ReturnIn => $"{document.DocumentNo} iadesinin bağlı olduğu satış faturalanmadan iade faturası kesilmez.",
        _ when document.Status != DocumentStatus.Posted => $"{document.DocumentNo} işlenmemiş belge faturalanmaz.",
        _ => $"{document.DocumentNo} faturalanacak bir satış veya iade değil."
    };

    private static ValidationException Invalid(string property, string message) =>
        new([new ValidationFailure(property, message)]);
}
