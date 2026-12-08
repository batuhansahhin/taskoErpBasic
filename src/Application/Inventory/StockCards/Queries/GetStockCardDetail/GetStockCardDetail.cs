using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Inventory;
using Tasko.Application.Inventory.StockCards.Queries.GetBundleComponents;
using Tasko.Domain.Enums;

namespace Tasko.Application.Inventory.StockCards.Queries.GetStockCardDetail;

[Authorize(Roles = RoleSets.InventoryRead)]
public record GetStockCardDetailQuery(int Id) : IRequest<StockCardDetailDto>;

public class StockCardDetailDto
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public int CategoryId { get; init; }

    public string CategoryCode { get; init; } = string.Empty;

    public string CategoryName { get; init; } = string.Empty;

    public string Barcode { get; init; } = string.Empty;

    public IReadOnlyList<string> ExtraBarcodes { get; init; } = [];

    public decimal VatRate { get; init; }

    public decimal PurchaseVatRate { get; init; }

    public decimal SalesVatRate { get; init; }

    public decimal CriticalStockLevel { get; init; }

    public decimal? MaxStockLevel { get; init; }

    public string Description { get; init; } = string.Empty;

    public decimal PurchaseUnitPrice { get; init; }

    public decimal PurchaseDiscountRate { get; init; }

    public decimal SalesDiscountRate { get; init; }

    public bool IsActive { get; init; }

    public StockCardType CardType { get; init; }

    public bool CardTypeLocked { get; init; }

    public string UnitCode { get; init; } = string.Empty;

    public int? ParentProductId { get; init; }

    public string ParentName { get; init; } = string.Empty;

    public string Color { get; init; } = string.Empty;

    public string Size { get; init; } = string.Empty;

    public bool IsBundle { get; init; }

    public bool CanPurchase { get; init; }

    public bool CanSell { get; init; }

    public decimal OnHand { get; init; }

    public decimal ReservedQuantity { get; init; }

    public decimal UnitCost { get; init; }

    public int? PreferredSupplierId { get; init; }

    public string PreferredSupplierName { get; init; } = string.Empty;

    public string SupplierProductCode { get; init; } = string.Empty;

    public decimal DefaultPackagingCost { get; init; }

    public decimal DefaultCommissionRate { get; init; }

    public IReadOnlyList<BundleComponentDto> Components { get; init; } = [];

    public IReadOnlyList<StockBalanceRowDto> Balances { get; init; } = [];

    public IReadOnlyList<StockMovementRowDto> Movements { get; init; } = [];

    public IReadOnlyList<PurchaseCostRowDto> Purchases { get; init; } = [];

    public string Slug { get; init; } = string.Empty;

    public string WebDescription { get; init; } = string.Empty;

    public bool IsPublishedOnB2C { get; init; }

    public decimal B2CSalePrice { get; init; }

    public bool IsPublishedOnB2B { get; init; }

    public decimal B2BWholesalePrice { get; init; }

    public int B2BMinOrderQuantity { get; init; } = 1;

    public IReadOnlyList<ProductImageDto> Images { get; init; } = [];
}

public class ProductImageDto
{
    public int Id { get; init; }

    public string ImageUrl { get; init; } = string.Empty;

    public int DisplayOrder { get; init; }

    public bool IsCover { get; init; }
}

public class StockBalanceRowDto
{
    public string WarehouseCode { get; init; } = string.Empty;

    public string WarehouseName { get; init; } = string.Empty;

    public decimal Quantity { get; init; }

    public decimal AverageUnitCost { get; init; }
}

public class StockMovementRowDto
{
    public string DocumentNo { get; init; } = string.Empty;

    public DateOnly DocumentDate { get; init; }

    public StockDocumentType DocumentType { get; init; }

    public decimal Quantity { get; init; }

    public decimal UnitCost { get; init; }

    public string WarehouseName { get; init; } = string.Empty;
}

public class PurchaseCostRowDto
{
    public string DocumentNo { get; init; } = string.Empty;

    public DateOnly DocumentDate { get; init; }

    public decimal Quantity { get; init; }

    public decimal UnitCost { get; init; }

    public string WarehouseName { get; init; } = string.Empty;
}

public class GetStockCardDetailQueryHandler : IRequestHandler<GetStockCardDetailQuery, StockCardDetailDto>
{
    private readonly IApplicationDbContext _context;

    public GetStockCardDetailQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<StockCardDetailDto> Handle(GetStockCardDetailQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var card = await _context.StockCards.AsNoTracking()
            .Include(item => item.Category)
            .Include(item => item.Parent)
            .Include(item => item.PreferredSupplier)
            .SingleOrDefaultAsync(item => item.Id == request.Id && item.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(request.Id, card);

        var extraBarcodes = await _context.StockCardBarcodes.AsNoTracking()
            .Where(item => item.StockCardId == card.Id)
            .OrderBy(item => item.Id)
            .Select(item => item.Barcode)
            .ToListAsync(cancellationToken);

        var balances = await _context.StockBalances.AsNoTracking()
            .Where(balance => balance.CompanyId == companyId && balance.StockCardId == card.Id)
            .Join(
                _context.Warehouses.AsNoTracking(),
                balance => balance.WarehouseId,
                warehouse => warehouse.Id,
                (balance, warehouse) => new StockBalanceRowDto
                {
                    WarehouseCode = warehouse.Code,
                    WarehouseName = warehouse.Name,
                    Quantity = balance.Quantity,
                    AverageUnitCost = balance.AverageUnitCost
                })
            .OrderBy(row => row.WarehouseCode)
            .ToListAsync(cancellationToken);

        var posted = await (
            from line in _context.StockDocumentLines.AsNoTracking()
            where line.StockCardId == card.Id
                && line.StockDocument.CompanyId == companyId
                && line.StockDocument.Status == DocumentStatus.Posted
            join entry in _context.StockLedgerEntries.AsNoTracking() on line.Id equals entry.StockDocumentLineId into entries
            from entry in entries.DefaultIfEmpty()
            orderby line.StockDocument.DocumentDate descending, line.Id descending
            select new
            {
                line.StockDocument.DocumentNo,
                line.StockDocument.DocumentDate,
                line.StockDocument.DocumentType,
                line.StockDocument.MovementSign,
                line.Quantity,
                line.UnitCost,
                WarehouseName = line.StockDocument.Warehouse.Name,
                LedgerQuantity = (decimal?)entry.Quantity
            }).ToListAsync(cancellationToken);

        var movements = posted.Select(line => new StockMovementRowDto
        {
            DocumentNo = line.DocumentNo,
            DocumentDate = line.DocumentDate,
            DocumentType = line.DocumentType,
            Quantity = StockMovementSign.Quantity(line.DocumentType, line.MovementSign, line.Quantity, line.LedgerQuantity),
            UnitCost = line.UnitCost,
            WarehouseName = line.WarehouseName
        }).ToList();

        var purchases = posted
            .Where(line => line.DocumentType == StockDocumentType.ManualEntry)
            .Select(line => new PurchaseCostRowDto
            {
                DocumentNo = line.DocumentNo,
                DocumentDate = line.DocumentDate,
                Quantity = line.Quantity,
                UnitCost = line.UnitCost,
                WarehouseName = line.WarehouseName
            })
            .ToList();

        var b2cSalePrice = await _context.ProductChannelPrices.AsNoTracking()
            .Where(price => price.StockCardId == card.Id && price.Channel == SalesChannel.B2C && price.IsActive)
            .Select(price => price.SalePrice)
            .FirstOrDefaultAsync(cancellationToken);

        var images = await _context.ProductImages.AsNoTracking()
            .Where(image => image.ProductId == card.Id)
            .OrderBy(image => image.DisplayOrder)
            .ThenBy(image => image.Id)
            .Select(image => new ProductImageDto
            {
                Id = image.Id,
                ImageUrl = image.ImageUrl,
                DisplayOrder = image.DisplayOrder,
                IsCover = image.IsCover
            })
            .ToListAsync(cancellationToken);

        var components = await _context.ProductBundleItems.AsNoTracking()
            .Where(item => item.BundleStockCardId == card.Id)
            .OrderBy(item => item.Id)
            .Select(item => new BundleComponentDto
            {
                StockCardId = item.ComponentStockCardId,
                Code = item.Component.Code,
                Name = item.Component.Name,
                Quantity = item.Quantity
            })
            .ToListAsync(cancellationToken);

        var onHand = card.IsBundle
            ? await BundleOnHandAsync(card.Id, companyId, cancellationToken)
            : balances.Sum(row => row.Quantity);
        var unitCost = card.IsBundle
            ? await BundleUnitCostAsync(card.Id, companyId, cancellationToken)
            : WeightedCost(balances);

        return new StockCardDetailDto
        {
            Id = card.Id,
            Code = card.Code,
            Name = card.Name,
            CategoryId = card.CategoryId,
            CategoryCode = card.Category.Code,
            CategoryName = card.Category.Name,
            Barcode = card.Barcode ?? string.Empty,
            ExtraBarcodes = extraBarcodes,
            VatRate = card.SalesVatRate,
            PurchaseVatRate = card.PurchaseVatRate,
            SalesVatRate = card.SalesVatRate,
            CriticalStockLevel = card.CriticalStockLevel,
            MaxStockLevel = card.MaxStockLevel,
            Description = card.Description ?? string.Empty,
            PurchaseUnitPrice = card.PurchaseUnitPrice,
            PurchaseDiscountRate = card.PurchaseDiscountRate,
            SalesDiscountRate = card.SalesDiscountRate,
            IsActive = card.IsActive,
            CardType = card.CardType,
            CardTypeLocked = await _context.StockDocumentLines.AnyAsync(line => line.StockCardId == card.Id, cancellationToken),
            UnitCode = card.UnitCode,
            ParentProductId = card.ParentProductId,
            ParentName = card.Parent?.Name ?? string.Empty,
            Color = card.Color ?? string.Empty,
            Size = card.Size ?? string.Empty,
            IsBundle = card.IsBundle,
            CanPurchase = card.CanPurchase,
            CanSell = card.CanSell,
            OnHand = onHand,
            ReservedQuantity = 0m,
            UnitCost = unitCost,
            PreferredSupplierId = card.PreferredSupplierId,
            PreferredSupplierName = card.PreferredSupplier?.Name ?? string.Empty,
            SupplierProductCode = card.SupplierProductCode ?? string.Empty,
            DefaultPackagingCost = card.Category.DefaultPackagingCost,
            DefaultCommissionRate = card.Category.DefaultCommissionRate,
            Components = components,
            Balances = balances,
            Movements = movements,
            Purchases = purchases,
            Slug = card.Slug ?? string.Empty,
            WebDescription = card.WebDescription ?? string.Empty,
            IsPublishedOnB2C = card.IsPublishedOnB2C,
            B2CSalePrice = b2cSalePrice,
            IsPublishedOnB2B = card.IsPublishedOnB2B,
            B2BWholesalePrice = card.B2BWholesalePrice,
            B2BMinOrderQuantity = card.B2BMinOrderQuantity,
            Images = images
        };
    }

    private static decimal WeightedCost(IReadOnlyList<StockBalanceRowDto> balances)
    {
        var quantity = balances.Sum(row => row.Quantity);
        if (quantity <= 0)
        {
            return balances.FirstOrDefault()?.AverageUnitCost ?? 0m;
        }

        return balances.Sum(row => row.Quantity * row.AverageUnitCost) / quantity;
    }

    private async Task<decimal> BundleOnHandAsync(int bundleId, int companyId, CancellationToken cancellationToken)
    {
        var recipe = await _context.ProductBundleItems.AsNoTracking()
            .Where(item => item.BundleStockCardId == bundleId)
            .ToListAsync(cancellationToken);
        if (recipe.Count == 0)
        {
            return 0m;
        }

        var warehouseId = await FirstWarehouseId(companyId, cancellationToken);
        if (warehouseId is null)
        {
            return 0m;
        }

        var componentIds = recipe.Select(item => item.ComponentStockCardId).ToList();
        var quantities = await _context.StockBalances.AsNoTracking()
            .Where(balance => balance.CompanyId == companyId
                && balance.WarehouseId == warehouseId
                && componentIds.Contains(balance.StockCardId))
            .Select(balance => new { balance.StockCardId, balance.Quantity })
            .ToListAsync(cancellationToken);

        decimal? available = null;
        foreach (var item in recipe)
        {
            var onHand = quantities.Where(row => row.StockCardId == item.ComponentStockCardId).Sum(row => row.Quantity);
            var possible = item.Quantity == 0 ? 0 : onHand / item.Quantity;
            available = available is null ? possible : Math.Min(available.Value, possible);
        }

        return available ?? 0m;
    }

    private async Task<decimal> BundleUnitCostAsync(int bundleId, int companyId, CancellationToken cancellationToken)
    {
        var recipe = await _context.ProductBundleItems.AsNoTracking()
            .Where(item => item.BundleStockCardId == bundleId)
            .ToListAsync(cancellationToken);
        var warehouseId = await FirstWarehouseId(companyId, cancellationToken);
        if (recipe.Count == 0 || warehouseId is null)
        {
            return 0m;
        }

        var componentIds = recipe.Select(item => item.ComponentStockCardId).ToList();
        var costs = await _context.StockBalances.AsNoTracking()
            .Where(balance => balance.CompanyId == companyId
                && balance.WarehouseId == warehouseId
                && componentIds.Contains(balance.StockCardId))
            .Select(balance => new { balance.StockCardId, balance.AverageUnitCost })
            .ToListAsync(cancellationToken);
        return recipe.Sum(item => item.Quantity * (costs.SingleOrDefault(cost => cost.StockCardId == item.ComponentStockCardId)?.AverageUnitCost ?? 0m));
    }

    private async Task<int?> FirstWarehouseId(int companyId, CancellationToken cancellationToken)
    {
        return await _context.Warehouses.AsNoTracking()
            .Where(item => item.CompanyId == companyId)
            .OrderBy(item => item.Code)
            .Select(item => (int?)item.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
