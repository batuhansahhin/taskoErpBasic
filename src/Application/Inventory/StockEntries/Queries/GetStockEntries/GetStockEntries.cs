using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;
using Tasko.Domain.Inventory;

namespace Tasko.Application.Inventory.StockEntries.Queries.GetStockEntries;

[Authorize(Roles = RoleSets.StockMovements)]
public record GetStockEntriesQuery(StockDocumentType DocumentType) : IRequest<IReadOnlyList<StockEntryListItemDto>>;

public class GetStockEntriesQueryValidator : AbstractValidator<GetStockEntriesQuery>
{
    public GetStockEntriesQueryValidator()
    {
        RuleFor(v => v.DocumentType)
            .Must(DocumentPostingRules.IsDefined)
            .WithMessage("Belge tipi için işleme kuralı yok.");
    }
}

public class GetStockEntriesQueryHandler : IRequestHandler<GetStockEntriesQuery, IReadOnlyList<StockEntryListItemDto>>
{
    private readonly IApplicationDbContext _context;

    public GetStockEntriesQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<StockEntryListItemDto>> Handle(GetStockEntriesQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);

        return await _context.StockDocuments
            .AsNoTracking()
            .Where(d => d.CompanyId == companyId && d.DocumentType == request.DocumentType)
            .OrderByDescending(d => d.DocumentDate)
            .ThenByDescending(d => d.Id)
            .Select(d => new StockEntryListItemDto
            {
                Id = d.Id,
                DocumentNo = d.DocumentNo,
                DocumentDate = d.DocumentDate,
                WarehouseName = d.Warehouse.Name,
                Status = d.Status,
                TotalQuantity = d.Lines.Sum(l => (decimal?)l.Quantity) ?? 0,
                InQuantity = d.Lines.Where(l => (l.MovementSign ?? d.MovementSign) == 1).Sum(l => (decimal?)l.Quantity) ?? 0,
                OutQuantity = d.Lines.Where(l => (l.MovementSign ?? d.MovementSign) == -1).Sum(l => (decimal?)l.Quantity) ?? 0,
                PostedStockQuantity = _context.StockLedgerEntries
                    .Where(e => e.StockDocumentId == d.Id)
                    .Sum(e => (decimal?)e.Quantity) ?? 0
            })
            .ToListAsync(cancellationToken);
    }
}
