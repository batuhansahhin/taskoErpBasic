using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;

namespace Tasko.Application.Finance.EArchive.Queries.GetEArchiveInvoiceDetails;

/// <summary>
/// Faturayı entegratör portalında kesmek için gereken veriler: alıcı (Bireysel/Kurumsal, VKN/TCKN ya da nihai tüketici
/// numarası), satırlar ve internet satışı bilgileri (web adresi, ödeme, taşıyıcı, gönderim tarihi).
/// </summary>
[Authorize(Roles = RoleSets.Finance)]
public record GetEArchiveInvoiceDetailsQuery(int DocumentId) : IRequest<EArchiveInvoiceDetailsDto>;

public class EArchiveInvoiceDetailsDto
{
    public int DocumentId { get; init; }

    public string DocumentNo { get; init; } = string.Empty;

    public DateOnly DocumentDate { get; init; }

    public string Channel { get; init; } = string.Empty;

    public string? OrderNumber { get; init; }

    /// <summary>Bireysel veya Kurumsal.</summary>
    public string ReceiverKind { get; init; } = "Bireysel";

    public string ReceiverName { get; init; } = string.Empty;

    public string ReceiverTaxNumber { get; init; } = string.Empty;

    public bool ReceiverTaxNumberMissing { get; init; }

    public string? Address { get; init; }

    public string? Phone { get; init; }

    public IReadOnlyList<EArchiveInvoiceDetailsLineDto> Lines { get; init; } = [];

    public decimal Total { get; init; }

    /// <summary>İade faturasında atıf yapılan satış faturası.</summary>
    public string? ReferenceInvoiceNo { get; init; }

    public EArchiveInternetSale? InternetSale { get; init; }

    /// <summary>Eksik zorunlu bilgi (vitrin adresi, taşıyıcı VKN'si); doluysa fatura bu haliyle kesilmemeli.</summary>
    public string? Warning { get; init; }
}

public record EArchiveInvoiceDetailsLineDto(string Name, decimal Quantity, decimal UnitPrice, decimal VatRate, decimal Amount);

public class GetEArchiveInvoiceDetailsQueryHandler : IRequestHandler<GetEArchiveInvoiceDetailsQuery, EArchiveInvoiceDetailsDto>
{
    private readonly IApplicationDbContext _context;

    public GetEArchiveInvoiceDetailsQueryHandler(IApplicationDbContext context) => _context = context;

    public async Task<EArchiveInvoiceDetailsDto> Handle(GetEArchiveInvoiceDetailsQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var document = await _context.StockDocuments.AsNoTracking()
            .Include(item => item.Lines)
            .ThenInclude(line => line.StockCard)
            .SingleOrDefaultAsync(item => item.Id == request.DocumentId && item.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(request.DocumentId, document);

        var saleId = document.DocumentType == StockDocumentType.ReturnIn ? document.SourceDocumentId ?? document.Id : document.Id;
        var order = await _context.MarketplaceOrders.AsNoTracking()
            .Where(item => item.StockDocumentId == saleId)
            .Select(item => new { item.OrderNumber, item.Channel, item.InvoiceType, item.CompanyTitle, item.Phone, item.City, item.District })
            .FirstOrDefaultAsync(cancellationToken);
        var details = await EArchiveDocuments.InvoiceDetailsAsync(_context, companyId, document, cancellationToken);
        var corporate = string.Equals(order?.InvoiceType, "Kurumsal", StringComparison.Ordinal)
            || details.ReceiverTaxNumber.Length == 10;
        var name = corporate && !string.IsNullOrWhiteSpace(order?.CompanyTitle)
            ? order.CompanyTitle
            : await EArchiveDocuments.CustomerNameAsync(_context, document, cancellationToken);
        var reference = document.DocumentType == StockDocumentType.ReturnIn && document.SourceDocumentId is int sourceId
            ? await _context.StockDocuments.AsNoTracking().Where(item => item.Id == sourceId).Select(item => item.InvoiceNo).SingleOrDefaultAsync(cancellationToken)
            : null;
        var lines = document.Lines
            .OrderBy(line => line.Id)
            .Select(line => new EArchiveInvoiceDetailsLineDto(
                line.StockCard.Name,
                line.Quantity,
                line.UnitPrice,
                line.VatRate,
                decimal.Round(line.Quantity * line.UnitPrice, 2, MidpointRounding.AwayFromZero)))
            .ToList();
        var place = string.Join(" / ", new[] { order?.District, order?.City }.Where(value => !string.IsNullOrWhiteSpace(value)));

        return new EArchiveInvoiceDetailsDto
        {
            DocumentId = document.Id,
            DocumentNo = document.DocumentNo,
            DocumentDate = document.DocumentDate,
            Channel = EArchiveDocuments.Channel(document.DocumentType, order?.Channel),
            OrderNumber = order?.OrderNumber,
            ReceiverKind = corporate ? "Kurumsal" : "Bireysel",
            ReceiverName = name,
            ReceiverTaxNumber = details.ReceiverTaxNumber,
            ReceiverTaxNumberMissing = details.ReceiverTaxNumber == EArchiveInternetSale.FinalConsumerTaxNumber,
            Address = string.IsNullOrWhiteSpace(document.PartyAddressText) ? (place.Length > 0 ? place : null) : document.PartyAddressText,
            Phone = order?.Phone,
            Lines = lines,
            Total = lines.Sum(line => line.Amount),
            ReferenceInvoiceNo = reference,
            InternetSale = details.InternetSale,
            Warning = details.Error
        };
    }
}
