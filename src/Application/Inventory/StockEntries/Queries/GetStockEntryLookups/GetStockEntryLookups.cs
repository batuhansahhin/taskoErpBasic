using ErpLite.Application.Common;
using ErpLite.Application.Common.Interfaces;
using ErpLite.Application.Common.Models;
using ErpLite.Application.Common.Security;

namespace ErpLite.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;

[Authorize]
public record GetStockEntryLookupsQuery : IRequest<StockEntryLookupsDto>;

public class StockEntryLookupsDto
{
    public IReadOnlyList<LookupDto> Warehouses { get; init; } = [];

    public IReadOnlyList<LookupDto> StockCards { get; init; } = [];
}

public class GetStockEntryLookupsQueryHandler : IRequestHandler<GetStockEntryLookupsQuery, StockEntryLookupsDto>
{
    private readonly IApplicationDbContext _context;

    public GetStockEntryLookupsQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<StockEntryLookupsDto> Handle(GetStockEntryLookupsQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);

        var warehouses = await _context.Warehouses
            .AsNoTracking()
            .Where(w => w.CompanyId == companyId)
            .OrderBy(w => w.Code)
            .Select(w => new LookupDto { Id = w.Id, Title = w.Code + " — " + w.Name })
            .ToListAsync(cancellationToken);

        var stockCards = await _context.StockCards
            .AsNoTracking()
            .Where(c => c.CompanyId == companyId && c.IsActive)
            .OrderBy(c => c.Code)
            .Select(c => new LookupDto { Id = c.Id, Title = c.Code + " — " + c.Name })
            .ToListAsync(cancellationToken);

        return new StockEntryLookupsDto
        {
            Warehouses = warehouses,
            StockCards = stockCards
        };
    }
}
