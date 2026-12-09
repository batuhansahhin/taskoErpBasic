using Tasko.Domain.Enums;

namespace Tasko.Domain.Inventory;

/// <summary>Hizmet kartı stok ve maliyet tutmaz: stok fişine eklenmez, satışta stok bakiyesi oluşturmaz.</summary>
public static class StockCardKinds
{
    public const string ServiceNotAllowedMessage = "Hizmet kartı stok fişine eklenemez.";

    public static bool TracksStock(StockCardType cardType) => cardType != StockCardType.Service;
}
