using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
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

    public string InvoiceNo { get; init; } = string.Empty;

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

    public IssueEArchiveInvoicesCommandHandler(
        IApplicationDbContext context,
        IEnumerable<IEArchiveInvoiceProvider> providers,
        TimeProvider timeProvider,
        ISecretProtector secrets)
    {
        _secrets = secrets;
        _context = context;
        _providers = providers;
        _timeProvider = timeProvider;
    }

    public async Task<IReadOnlyList<IssuedEArchiveInvoiceDto>> Handle(IssueEArchiveInvoicesCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var provider = _providers.SingleOrDefault(item => item.Provider == request.Provider)
            ?? throw new ValidationException([new ValidationFailure(nameof(request.Provider), "E-arşiv sağlayıcısı yok.")]);
        var credential = await _context.EArchiveCredentials.AsNoTracking()
            .SingleOrDefaultAsync(item => item.CompanyId == companyId && item.Provider == request.Provider, cancellationToken);
        EArchiveConnection? connection = credential is null
            ? null
            : new EArchiveConnection(
                credential.BaseUrl,
                _secrets.Unprotect(credential.ApiKey),
                _secrets.Unprotect(credential.ApiSecret),
                credential.CompanyOrSupplierId);

        var documents = await _context.StockDocuments
            .Include(document => document.Lines)
            .ThenInclude(line => line.StockCard)
            .Where(document => document.CompanyId == companyId && request.DocumentIds.Contains(document.Id))
            .ToListAsync(cancellationToken);
        if (documents.Count != request.DocumentIds.Distinct().Count())
        {
            throw new ValidationException([new ValidationFailure(nameof(request.DocumentIds), "Belge bulunamadı.")]);
        }

        var issued = new List<IssuedEArchiveInvoiceDto>();
        foreach (var document in documents)
        {
            if (document.Status != DocumentStatus.Posted
                || document.DocumentType != StockDocumentType.MarketplaceSale)
            {
                throw new ValidationException([new ValidationFailure(nameof(request.DocumentIds), $"{document.DocumentNo} faturalanacak bir satış değil.")]);
            }

            if (document.IsInvoiced)
            {
                throw new ValidationException([new ValidationFailure(nameof(request.DocumentIds), $"{document.DocumentNo} zaten faturalandı.")]);
            }

            if (document.DocumentType == StockDocumentType.MarketplaceSale)
            {
                var shipped = await _context.MarketplaceOrders.AnyAsync(
                    order => order.StockDocumentId == document.Id && order.Status == MarketplaceOrderStatus.Shipped,
                    cancellationToken);
                if (!shipped)
                {
                    throw new ValidationException([new ValidationFailure(nameof(request.DocumentIds), $"{document.DocumentNo} kargolanmadan faturalanmaz.")]);
                }
            }

            var cancelled = await _context.MarketplaceOrders.AnyAsync(
                order => order.StockDocumentId == document.Id && order.Status == MarketplaceOrderStatus.Cancelled,
                cancellationToken);
            if (cancelled)
            {
                throw new ValidationException([new ValidationFailure(nameof(request.DocumentIds), $"{document.DocumentNo} iptal sipariş faturalanmaz.")]);
            }

            var customerName = await _context.MarketplaceOrders
                .Where(order => order.StockDocumentId == document.Id)
                .Select(order => order.CustomerName)
                .FirstOrDefaultAsync(cancellationToken);
            var draft = new EArchiveDraft(
                document.DocumentNo,
                document.DocumentType,
                document.DocumentDate,
                string.IsNullOrWhiteSpace(customerName) ? "Perakende" : customerName,
                document.Lines.Sum(line => line.Quantity * line.UnitPrice),
                document.Lines.Select(line => new EArchiveDraftLine(line.StockCard.Name, line.Quantity, line.UnitPrice)).ToList());
            string invoiceNo;
            try
            {
                invoiceNo = await provider.IssueAsync(draft, connection, cancellationToken);
            }
            catch (InvalidOperationException ex)
            {
                throw new ValidationException([new ValidationFailure(nameof(request.Provider), ex.Message)]);
            }

            var isDemo = invoiceNo.StartsWith("EA-DEMO-", StringComparison.OrdinalIgnoreCase);
            if (isDemo)
            {
                // Demo numbers must never look like a sealed production invoice.
                throw new ValidationException([new ValidationFailure(
                    nameof(request.Provider),
                    "E-arşiv API anahtarı yok. Sağlayıcı anahtarını kaydedin (demo fatura numarası üretimi kapalı).")]);
            }

            document.IsInvoiced = true;
            document.InvoiceNo = invoiceNo;
            document.EArchiveProvider = request.Provider;
            document.InvoicedAt = _timeProvider.GetUtcNow();
            issued.Add(new IssuedEArchiveInvoiceDto
            {
                DocumentId = document.Id,
                DocumentNo = document.DocumentNo,
                InvoiceNo = invoiceNo,
                IsDemo = false
            });
        }

        await _context.SaveChangesAsync(cancellationToken);
        return issued;
    }
}
