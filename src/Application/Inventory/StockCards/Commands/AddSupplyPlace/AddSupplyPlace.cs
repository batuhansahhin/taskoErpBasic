using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Entities;

namespace Tasko.Application.Inventory.StockCards.Commands.AddSupplyPlace;

[Authorize(Roles = RoleSets.InventoryWrite)]
public record AddSupplyPlaceCommand : IRequest<int>
{
    public int StockCardId { get; init; }

    public int SupplierId { get; init; }

    public string SupplierStockCode { get; init; } = string.Empty;
}

public class AddSupplyPlaceCommandHandler : IRequestHandler<AddSupplyPlaceCommand, int>
{
    private readonly IApplicationDbContext _context;

    public AddSupplyPlaceCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(AddSupplyPlaceCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var place = new StockSupplyPlace
        {
            CompanyId = companyId,
            StockCardId = request.StockCardId,
            SupplierId = request.SupplierId,
            SupplierStockCode = request.SupplierStockCode.Trim()
        };

        _context.StockSupplyPlaces.Add(place);
        await _context.SaveChangesAsync(cancellationToken);
        return place.Id;
    }
}
