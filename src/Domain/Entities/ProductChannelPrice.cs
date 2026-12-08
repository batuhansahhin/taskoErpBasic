namespace Tasko.Domain.Entities;

public class ProductChannelPrice : BaseEntity
{
    public int CompanyId { get; set; }

    public int StockCardId { get; set; }

    public SalesChannel Channel { get; set; }

    public decimal SalePrice { get; set; }

    public decimal VatRate { get; set; }

    public decimal CommissionRate { get; set; }

    public decimal OutgoingShippingCost { get; set; }

    public decimal ReturnShippingCost { get; set; }

    public decimal ExtraLogisticsFee { get; set; }

    public decimal PackagingCost { get; set; }

    public decimal PlatformServiceFee { get; set; }

    public decimal WithholdingTaxRate { get; set; }

    public decimal AdCostRate { get; set; }

    public decimal EstimatedReturnRate { get; set; }

    public decimal DamageLossRate { get; set; }

    public bool IsActive { get; set; } = true;

    public StockCard StockCard { get; set; } = null!;
}
