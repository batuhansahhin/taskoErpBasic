using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Finance.EArchive.Commands.CancelEArchiveInvoice;

/// <summary>
/// Sprint 9.2: kesilmiş e-arşiv faturasını sağlayıcıda iptal eder. İptal edilen numara belgede saklanır, belge havuza
/// döner ve yeniden faturalanabilir. Faturası kesilmiş iadesi olan satışın faturası, önce iade faturası iptal edilmeden
/// iptal edilmez.
/// </summary>
[Authorize(Roles = RoleSets.Finance)]
public record CancelEArchiveInvoiceCommand : IRequest
{
    public int DocumentId { get; init; }

    public string? Reason { get; init; }
}

public class CancelEArchiveInvoiceCommandValidator : AbstractValidator<CancelEArchiveInvoiceCommand>
{
    public CancelEArchiveInvoiceCommandValidator()
    {
        RuleFor(command => command.DocumentId).GreaterThan(0).WithMessage("Belge seçin.");
        RuleFor(command => command.Reason).MaximumLength(200);
    }
}

public class CancelEArchiveInvoiceCommandHandler : IRequestHandler<CancelEArchiveInvoiceCommand>
{
    private readonly IApplicationDbContext _context;
    private readonly IEnumerable<IEArchiveInvoiceProvider> _providers;
    private readonly ISecretProtector _secrets;
    private readonly TimeProvider _timeProvider;
    private readonly IInvoiceFileStore _files;

    public CancelEArchiveInvoiceCommandHandler(
        IApplicationDbContext context,
        IEnumerable<IEArchiveInvoiceProvider> providers,
        ISecretProtector secrets,
        TimeProvider timeProvider,
        IInvoiceFileStore files)
    {
        _files = files;
        _context = context;
        _providers = providers;
        _secrets = secrets;
        _timeProvider = timeProvider;
    }

    public async Task Handle(CancelEArchiveInvoiceCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var document = await _context.StockDocuments
            .SingleOrDefaultAsync(item => item.Id == request.DocumentId && item.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(request.DocumentId, document);
        if (!document.IsInvoiced || document.InvoiceNo is null || document.EArchiveProvider is not EArchiveProvider providerKind)
        {
            throw Invalid($"{document.DocumentNo} için kesilmiş fatura yok.");
        }

        var invoicedReturns = await _context.StockDocuments.AsNoTracking()
            .Where(item => item.SourceDocumentId == document.Id && item.DocumentType == StockDocumentType.ReturnIn && item.IsInvoiced)
            .Select(item => item.DocumentNo)
            .ToListAsync(cancellationToken);
        if (invoicedReturns.Count > 0)
        {
            throw Invalid($"Önce iade faturalarını iptal edin: {string.Join(", ", invoicedReturns)}.");
        }

        if (providerKind == EArchiveProvider.Manual)
        {
            // Fatura entegratör portalında kesildi; iptali de orada yapılır. Burada yalnız bağlantı ve PDF kaldırılır.
            if (document.InvoicePdfToken is { } token)
            {
                await _files.DeleteAsync(companyId, token, cancellationToken);
            }
        }
        else
        {
            var provider = _providers.SingleOrDefault(item => item.Provider == providerKind)
                ?? throw Invalid("E-arşiv sağlayıcısı yok.");
            var connection = await EArchiveDocuments.ConnectionAsync(_context, _secrets, companyId, providerKind, cancellationToken);
            try
            {
                await provider.CancelAsync(
                    new EArchiveCancellation(document.InvoiceNo, document.DocumentNo, string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim()),
                    connection,
                    cancellationToken);
            }
            catch (InvalidOperationException ex)
            {
                throw Invalid(ex.Message);
            }
        }

        document.CancelledInvoiceNo = document.InvoiceNo;
        document.InvoiceCancelledAt = _timeProvider.GetUtcNow();
        document.IsInvoiced = false;
        document.InvoiceNo = null;
        document.EArchiveProvider = null;
        document.InvoicedAt = null;
        // İptal edilen faturanın ETTN'si kullanıldı; yeniden kesim yeni bir fatura ve yeni ETTN'dir.
        document.InvoiceEttn = null;
        document.InvoicePdfUrl = null;
        document.InvoicePdfToken = null;
        document.InvoiceDate = null;
        await _context.SaveChangesAsync(cancellationToken);
    }

    private static ValidationException Invalid(string message) =>
        new([new ValidationFailure(nameof(CancelEArchiveInvoiceCommand.DocumentId), message)]);
}
