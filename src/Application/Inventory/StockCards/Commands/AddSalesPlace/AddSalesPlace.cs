using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Entities;

namespace Tasko.Application.Inventory.StockCards.Commands.AddSalesPlace;

[Authorize(Roles = RoleSets.InventoryWrite)]
public record AddSalesPlaceCommand : IRequest<int>
{
    public int StockCardId { get; init; }

    public int CustomerId { get; init; }

    public string CustomerStockCode { get; init; } = string.Empty;
}

public class AddSalesPlaceCommandHandler : IRequestHandler<AddSalesPlaceCommand, int>
{
    private readonly IApplicationDbContext _context;

    public AddSalesPlaceCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(AddSalesPlaceCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var place = new StockSalesPlace
        {
            CompanyId = companyId,
            StockCardId = request.StockCardId,
            CustomerId = request.CustomerId,
            CustomerStockCode = request.CustomerStockCode.Trim()
        };

        _context.StockSalesPlaces.Add(place);
        await _context.SaveChangesAsync(cancellationToken);
        return place.Id;
    }
}
