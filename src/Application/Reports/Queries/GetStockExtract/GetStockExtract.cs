using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Inventory;
using Tasko.Domain.Enums;

namespace Tasko.Application.Reports.Queries.GetStockExtract;

[Authorize(Roles = RoleSets.StockReports)]
public record GetStockExtractQuery : IRequest<StockExtractDto>
{
    public int StockCardId { get; init; }

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }
}

public class GetStockExtractQueryValidator : AbstractValidator<GetStockExtractQuery>
{
    public GetStockExtractQueryValidator()
    {
        RuleFor(query => query.StockCardId).GreaterThan(0).WithMessage("Ürün seçin.");
        RuleFor(query => query).Must(query => query.From is null || query.To is null || query.From <= query.To)
            .WithMessage("Başlangıç tarihi bitişten sonra olamaz.");
    }
}

public class StockExtractDto
{
    public int StockCardId { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public decimal OpeningBalance { get; init; }

    public decimal ClosingBalance { get; init; }

    public IReadOnlyList<StockExtractLineDto> Lines { get; init; } = [];
}

public class StockExtractLineDto
{
    public DateOnly DocumentDate { get; init; }

    public string DocumentNo { get; init; } = string.Empty;

    public StockDocumentType DocumentType { get; init; }

    public string DocumentTitle { get; init; } = string.Empty;

    public string WarehouseName { get; init; } = string.Empty;

    public decimal InQuantity { get; init; }

    public decimal OutQuantity { get; init; }

    public decimal UnitCost { get; init; }

    public decimal Balance { get; init; }
}

public class GetStockExtractQueryHandler : IRequestHandler<GetStockExtractQuery, StockExtractDto>
{
    private readonly IApplicationDbContext _context;

    public GetStockExtractQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<StockExtractDto> Handle(GetStockExtractQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var card = await _context.StockCards.AsNoTracking()
            .Where(item => item.Id == request.StockCardId && item.CompanyId == companyId)
            .Select(item => new { item.Id, item.Code, item.Name })
            .SingleOrDefaultAsync(cancellationToken);
        Guard.Against.NotFound(request.StockCardId, card);

        var rows = await (
            from line in _context.StockDocumentLines.AsNoTracking()
            where line.StockCardId == card.Id
                && line.StockDocument.CompanyId == companyId
                && line.StockDocument.Status == DocumentStatus.Posted
            join entry in _context.StockLedgerEntries.AsNoTracking() on line.Id equals entry.StockDocumentLineId into entries
            from entry in entries.DefaultIfEmpty()
            orderby line.StockDocument.DocumentDate, line.Id
            select new
            {
                line.Id,
                line.StockDocument.DocumentNo,
                line.StockDocument.DocumentDate,
                line.StockDocument.DocumentType,
                line.StockDocument.MovementSign,
                line.Quantity,
                line.UnitCost,
                WarehouseName = line.StockDocument.Warehouse.Name,
                LedgerQuantity = (decimal?)entry.Quantity
            }).ToListAsync(cancellationToken);

        var signed = rows.Select(row => new
        {
            row.DocumentNo,
            row.DocumentDate,
            row.DocumentType,
            row.UnitCost,
            row.WarehouseName,
            Quantity = StockMovementSign.Quantity(row.DocumentType, row.MovementSign, row.Quantity, row.LedgerQuantity)
        }).ToList();

        var opening = request.From is DateOnly from
            ? signed.Where(row => row.DocumentDate < from).Sum(row => row.Quantity)
            : 0m;
        var window = signed.Where(row =>
            (request.From is null || row.DocumentDate >= request.From)
            && (request.To is null || row.DocumentDate <= request.To));

        var balance = opening;
        var lines = new List<StockExtractLineDto>();
        foreach (var row in window)
        {
            balance += row.Quantity;
            lines.Add(new StockExtractLineDto
            {
                DocumentDate = row.DocumentDate,
                DocumentNo = row.DocumentNo,
                DocumentType = row.DocumentType,
                DocumentTitle = StockMovementSign.Title(row.DocumentType),
                WarehouseName = row.WarehouseName,
                InQuantity = row.Quantity > 0 ? row.Quantity : 0m,
                OutQuantity = row.Quantity < 0 ? -row.Quantity : 0m,
                UnitCost = row.UnitCost,
                Balance = balance
            });
        }

        return new StockExtractDto
        {
            StockCardId = card.Id,
            Code = card.Code,
            Name = card.Name,
            OpeningBalance = opening,
            ClosingBalance = balance,
            Lines = lines
        };
    }
}
