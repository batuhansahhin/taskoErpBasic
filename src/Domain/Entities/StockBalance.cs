using Tasko.Domain.Exceptions;

namespace Tasko.Domain.Entities;

public class StockBalance : BaseEntity
{
    public int CompanyId { get; set; }

    public int WarehouseId { get; set; }

    public int StockCardId { get; set; }

    public decimal Quantity { get; set; }

    public decimal AverageUnitCost { get; set; }

    public long RowVersion { get; set; }

    public static StockBalance Open(int companyId, int warehouseId, int stockCardId)
    {
        return new StockBalance
        {
            CompanyId = companyId,
            WarehouseId = warehouseId,
            StockCardId = stockCardId
        };
    }

    public void Apply(decimal signedQuantity, decimal unitCost)
    {
        if (signedQuantity == 0)
        {
            throw new DocumentPostingException("Stok hareketi sıfır olamaz.");
        }

        if (unitCost < 0)
        {
            throw new DocumentPostingException("Birim maliyet negatif olamaz.");
        }

        if (signedQuantity > 0)
        {
            var nextQuantity = Quantity + signedQuantity;
            AverageUnitCost = ((Quantity * AverageUnitCost) + (signedQuantity * unitCost)) / nextQuantity;
            Quantity = nextQuantity;
        }
        else
        {
            var outgoing = -signedQuantity;
            if (outgoing > Quantity)
            {
                throw new DocumentPostingException("Satılabilir stok yetersiz.");
            }

            Quantity -= outgoing;
        }

        RowVersion++;
    }
}
