using Tasko.Domain.Enums;
using Tasko.Domain.Inventory;

namespace Tasko.Application.Inventory;

public static class StockMovementSign
{
    public static decimal Quantity(StockDocumentType type, int? movementSign, decimal quantity, decimal? ledgerQuantity)
    {
        if (ledgerQuantity is decimal signed)
        {
            return signed;
        }

        if (movementSign is 0)
        {
            return 0m;
        }

        if (movementSign is int sign)
        {
            return quantity * sign;
        }

        return quantity * DocumentPostingRules.For(type).StockSign;
    }

    public static string Title(StockDocumentType type) => type switch
    {
        StockDocumentType.ManualEntry => "Mal Girişi",
        StockDocumentType.ReturnIn => "İade",
        StockDocumentType.WasteOut => "Fire",
        StockDocumentType.CountDiff => "Sayım",
        StockDocumentType.MarketplaceSale => "Pazaryeri Kargo",
        StockDocumentType.B2BSale => "Bayi Satışı",
        StockDocumentType.OpeningEntry => "Devir",
        StockDocumentType.Transfer => "Depo Transferi",
        _ => type.ToString()
    };
}
