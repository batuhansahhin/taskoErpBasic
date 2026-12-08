namespace Tasko.Domain.Entities;

public class ProductBundleItem : BaseEntity
{
    public int CompanyId { get; set; }

    public int BundleStockCardId { get; set; }

    public int ComponentStockCardId { get; set; }

    public decimal Quantity { get; set; }

    public StockCard Bundle { get; set; } = null!;

    public StockCard Component { get; set; } = null!;

    public static ProductBundleItem Create(int companyId, int bundleStockCardId, int componentStockCardId, decimal quantity)
    {
        if (bundleStockCardId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(bundleStockCardId));
        }

        if (componentStockCardId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(componentStockCardId));
        }

        if (bundleStockCardId == componentStockCardId)
        {
            throw new ArgumentException("Set kendisini bileşen olarak alamaz.");
        }

        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "Reçete miktarı sıfırdan büyük olmalı.");
        }

        return new ProductBundleItem
        {
            CompanyId = companyId,
            BundleStockCardId = bundleStockCardId,
            ComponentStockCardId = componentStockCardId,
            Quantity = quantity
        };
    }
}
