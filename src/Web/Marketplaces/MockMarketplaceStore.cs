using System.Globalization;
using Tasko.Domain.Enums;

namespace Tasko.Web.Marketplaces;

public interface IMockMarketplaceStore
{
    MockOrder AddOrder(MockOrderDraft draft);

    bool Cancel(SalesChannel channel, string orderNumber);

    void RecordStock(SalesChannel channel, string barcode, int quantity);

    IReadOnlyList<MockOrder> Orders(SalesChannel channel);

    MockMarketplaceState Snapshot();
}

public sealed record MockOrderDraft(
    SalesChannel Channel,
    string Barcode,
    decimal Quantity,
    string? CustomerName,
    string? City,
    string? District,
    string? CargoTrackingCode,
    decimal? Price);

public sealed class MockOrder
{
    public required SalesChannel Channel { get; init; }

    public int PackageId { get; init; }

    public required string OrderNumber { get; init; }

    public required string Status { get; set; }

    public required string CustomerName { get; init; }

    public required string City { get; init; }

    public required string District { get; init; }

    public required string CargoTrackingCode { get; init; }

    public required string Barcode { get; init; }

    public decimal Quantity { get; init; }

    public decimal Price { get; init; }

    public DateTimeOffset CreatedAt { get; init; }
}

public sealed record MockStockNotice(SalesChannel Channel, string Barcode, int Quantity, DateTimeOffset ReceivedAt);

public sealed record MockMarketplaceState(IReadOnlyList<MockOrder> Orders, IReadOnlyList<MockStockNotice> Stock);

public sealed class MockMarketplaceStore : IMockMarketplaceStore
{
    private readonly object _gate = new();
    private readonly List<MockOrder> _orders = [];
    private readonly Dictionary<string, MockStockNotice> _stock = new(StringComparer.Ordinal);
    private int _sequence = 1000;

    public MockOrder AddOrder(MockOrderDraft draft)
    {
        lock (_gate)
        {
            _sequence++;
            var packageId = draft.Channel == SalesChannel.Ciceksepeti ? 882200 + _sequence : _sequence;
            var order = new MockOrder
            {
                Channel = draft.Channel,
                PackageId = packageId,
                OrderNumber = draft.Channel switch
                {
                    SalesChannel.Hepsiburada => $"HB-{_sequence.ToString(CultureInfo.InvariantCulture)}",
                    SalesChannel.Ciceksepeti => packageId.ToString(CultureInfo.InvariantCulture),
                    _ => $"TY-{_sequence.ToString(CultureInfo.InvariantCulture)}"
                },
                Status = "Created",
                CustomerName = string.IsNullOrWhiteSpace(draft.CustomerName) ? DefaultCustomer(draft.Channel) : draft.CustomerName.Trim(),
                City = string.IsNullOrWhiteSpace(draft.City) ? DefaultCity(draft.Channel) : draft.City.Trim(),
                District = string.IsNullOrWhiteSpace(draft.District) ? DefaultDistrict(draft.Channel) : draft.District.Trim(),
                CargoTrackingCode = string.IsNullOrWhiteSpace(draft.CargoTrackingCode) ? $"KRG{_sequence.ToString(CultureInfo.InvariantCulture)}" : draft.CargoTrackingCode.Trim(),
                Barcode = draft.Barcode.Trim(),
                Quantity = draft.Quantity,
                Price = draft.Price is > 0 ? draft.Price.Value : 170.90m,
                CreatedAt = DateTimeOffset.UtcNow
            };
            _orders.Add(order);
            return order;
        }
    }

    public bool Cancel(SalesChannel channel, string orderNumber)
    {
        lock (_gate)
        {
            var order = _orders.LastOrDefault(item => item.Channel == channel && item.OrderNumber == orderNumber);
            if (order is null)
            {
                return false;
            }

            order.Status = "Cancelled";
            return true;
        }
    }

    public void RecordStock(SalesChannel channel, string barcode, int quantity)
    {
        if (string.IsNullOrWhiteSpace(barcode))
        {
            return;
        }

        lock (_gate)
        {
            _stock[$"{channel}:{barcode}"] = new MockStockNotice(channel, barcode, quantity, DateTimeOffset.UtcNow);
        }
    }

    public IReadOnlyList<MockOrder> Orders(SalesChannel channel)
    {
        lock (_gate)
        {
            return _orders.Where(item => item.Channel == channel).ToList();
        }
    }

    public MockMarketplaceState Snapshot()
    {
        lock (_gate)
        {
            return new MockMarketplaceState(_orders.ToList(), _stock.Values.OrderBy(item => item.Channel).ThenBy(item => item.Barcode).ToList());
        }
    }

    private static string DefaultCustomer(SalesChannel channel) => channel switch
    {
        SalesChannel.Hepsiburada => "Mehmet Kaya",
        SalesChannel.Ciceksepeti => "Zeynep Demir",
        _ => "Ayşe Yılmaz"
    };

    private static string DefaultCity(SalesChannel channel) => channel switch
    {
        SalesChannel.Hepsiburada => "İstanbul",
        SalesChannel.Ciceksepeti => "Ankara",
        _ => "Kocaeli"
    };

    private static string DefaultDistrict(SalesChannel channel) => channel switch
    {
        SalesChannel.Hepsiburada => "Kadıköy",
        SalesChannel.Ciceksepeti => "Çankaya",
        _ => "İzmit"
    };
}
