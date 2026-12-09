using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Sales.Marketplace;
using Tasko.Application.Sales.Orders.Commands.CreateManualOrder;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Inventory;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.Orders.Commands.ImportOrdersExcel;

[Authorize(Roles = RoleSets.Channels)]
public record ImportOrdersExcelCommand(byte[] Content, bool DryRun) : IRequest<IReadOnlyList<OrderImportRowDto>>;

public class OrderImportRowDto
{
    public int RowNumber { get; init; }

    public string OrderNumber { get; init; } = string.Empty;

    public bool IsValid { get; init; }

    public string? Error { get; init; }

    public string? DocumentNo { get; init; }
}

public class ImportOrdersExcelCommandHandler : IRequestHandler<ImportOrdersExcelCommand, IReadOnlyList<OrderImportRowDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IOrderExcelWorkbook _workbook;
    private readonly ISender _sender;

    public ImportOrdersExcelCommandHandler(IApplicationDbContext context, IOrderExcelWorkbook workbook, ISender sender)
    {
        _context = context;
        _workbook = workbook;
        _sender = sender;
    }

    public async Task<IReadOnlyList<OrderImportRowDto>> Handle(ImportOrdersExcelCommand request, CancellationToken cancellationToken)
    {
        IReadOnlyList<OrderExcelRow> parsed;
        try
        {
            parsed = _workbook.Read(request.Content);
        }
        catch (Exception ex) when (ex is not ValidationException)
        {
            throw new ValidationException([new ValidationFailure("file", "Excel dosyası okunamadı.")]);
        }

        if (parsed.Count == 0)
        {
            throw new ValidationException([new ValidationFailure("file", "Excel dosyasında sipariş satırı yok.")]);
        }

        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var stock = await OrderAvailability.ListAsync(_context, companyId, cancellationToken);
        var net = stock.ToDictionary(row => row.StockCardId, row => row.NetQuantity);
        var recipes = await _context.ProductBundleItems.AsNoTracking()
            .Where(item => item.CompanyId == companyId)
            .ToListAsync(cancellationToken);
        var prices = await _context.ProductChannelPrices.AsNoTracking()
            .Where(item => item.CompanyId == companyId && item.IsActive)
            .ToListAsync(cancellationToken);
        var drafts = parsed.Select(row => new DraftRow(row)).ToList();
        foreach (var row in drafts)
        {
            row.Error = Validate(row.Source, out var channel);
            row.Channel = channel;
        }

        foreach (var group in drafts.GroupBy(row => string.IsNullOrWhiteSpace(row.Source.OrderNumber) ? $"satir-{row.Source.RowNumber}" : row.Source.OrderNumber.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            var header = group.First();
            if (group.Any(row => row.Channel != header.Channel && row.Error is null && header.Error is null))
            {
                Stamp(group, "Aynı sipariş numarasında kanal farklı.");
            }

            var customer = group.Select(row => row.Source.CustomerName.Trim()).FirstOrDefault(name => name.Length > 0) ?? string.Empty;
            if (group.Any(row => row.Error is null && !string.Equals(row.Source.CustomerName.Trim(), customer, StringComparison.OrdinalIgnoreCase)))
            {
                Stamp(group, "Aynı sipariş numarasında müşteri farklı.");
            }

            if (group.Any(row => row.Error is not null))
            {
                continue;
            }

            var requirements = new Dictionary<int, decimal>();
            foreach (var row in group)
            {
                var match = await OrderBarcodes.MatchAsync(_context, companyId, row.Channel, [row.Source.Barcode], cancellationToken);
                if (match.Missing.Count > 0 || !match.Resolved.TryGetValue(row.Source.Barcode.Trim(), out var card))
                {
                    row.Error = $"Barkod eşleşmedi: {row.Source.Barcode}";
                    continue;
                }

                var price = row.Source.UnitPrice is > 0
                    ? row.Source.UnitPrice
                    : CardPrices.Marketplace(prices.FirstOrDefault(item => item.StockCardId == card.Id && item.Channel == row.Channel && item.SalePrice > 0)?.SalePrice, card);
                if (price is not > 0)
                {
                    row.Error = $"{card.Name} için kanal satış fiyatı yok.";
                    continue;
                }

                if (card.IsBundle)
                {
                    var recipe = recipes.Where(item => item.BundleStockCardId == card.Id).ToList();
                    if (recipe.Count == 0)
                    {
                        row.Error = $"{card.Name} reçetesi yok.";
                        continue;
                    }

                    foreach (var item in recipe)
                    {
                        requirements[item.ComponentStockCardId] = requirements.GetValueOrDefault(item.ComponentStockCardId) + (row.Source.Quantity * item.Quantity);
                    }
                }
                else
                {
                    requirements[card.Id] = requirements.GetValueOrDefault(card.Id) + row.Source.Quantity;
                }
            }

            if (group.Any(row => row.Error is not null))
            {
                continue;
            }

            var shortStock = requirements.Any(item => item.Value > net.GetValueOrDefault(item.Key));
            if (shortStock)
            {
                Stamp(group, "Satılabilir stok yetersiz.");
                continue;
            }

            foreach (var item in requirements)
            {
                net[item.Key] = net.GetValueOrDefault(item.Key) - item.Value;
            }
        }

        if (!request.DryRun)
        {
            foreach (var group in drafts.GroupBy(row => string.IsNullOrWhiteSpace(row.Source.OrderNumber) ? $"satir-{row.Source.RowNumber}" : row.Source.OrderNumber.Trim(), StringComparer.OrdinalIgnoreCase))
            {
                if (group.Any(row => row.Error is not null))
                {
                    continue;
                }

                var first = group.First().Source;
                try
                {
                    var created = await _sender.Send(new CreateManualOrderCommand
                    {
                        Channel = group.First().Channel,
                        OrderNumber = string.IsNullOrWhiteSpace(first.OrderNumber) ? null : first.OrderNumber.Trim(),
                        CustomerName = first.CustomerName,
                        Phone = first.Phone,
                        City = first.City,
                        District = first.District,
                        Address = first.Address,
                        CargoTrackingCode = first.CargoCode,
                        Lines = group.Select(row => new ManualOrderLine
                        {
                            Barcode = row.Source.Barcode,
                            Quantity = row.Source.Quantity,
                            UnitPrice = row.Source.UnitPrice
                        }).ToList()
                    }, cancellationToken);
                    foreach (var row in group)
                    {
                        row.DocumentNo = created.DocumentNo;
                        row.ImportedOrderNumber = created.OrderNumber;
                    }
                }
                catch (ValidationException ex)
                {
                    Stamp(group, string.Join(" ", ex.Errors.SelectMany(error => error.Value)));
                }
            }
        }

        return drafts.Select(row => new OrderImportRowDto
        {
            RowNumber = row.Source.RowNumber,
            OrderNumber = row.ImportedOrderNumber ?? row.Source.OrderNumber,
            IsValid = row.Error is null,
            Error = row.Error,
            DocumentNo = row.DocumentNo
        }).ToList();
    }

    private static string? Validate(OrderExcelRow row, out SalesChannel channel)
    {
        channel = SalesChannel.Trendyol;
        if (!TryChannel(row.Channel, out channel))
        {
            return "Kanal Trendyol, Hepsiburada veya Çiçeksepeti olmalı.";
        }

        if (string.IsNullOrWhiteSpace(row.CustomerName))
        {
            return "Müşteri adı zorunludur.";
        }

        if (string.IsNullOrWhiteSpace(row.Barcode))
        {
            return "Barkod zorunludur.";
        }

        if (row.Quantity <= 0)
        {
            return "Miktar sıfırdan büyük olmalı.";
        }

        return null;
    }

    private static bool TryChannel(string value, out SalesChannel channel)
    {
        var text = value.Trim().Replace(" ", string.Empty, StringComparison.Ordinal).ToLowerInvariant();
        text = text.Replace("ç", "c", StringComparison.Ordinal).Replace("ı", "i", StringComparison.Ordinal);
        channel = text switch
        {
            "trendyol" => SalesChannel.Trendyol,
            "hepsiburada" => SalesChannel.Hepsiburada,
            "ciceksepeti" => SalesChannel.Ciceksepeti,
            _ => SalesChannel.Trendyol
        };
        return text is "trendyol" or "hepsiburada" or "ciceksepeti";
    }

    private static void Stamp(IEnumerable<DraftRow> rows, string error)
    {
        foreach (var row in rows.Where(item => item.Error is null))
        {
            row.Error = error;
        }
    }

    private sealed class DraftRow(OrderExcelRow source)
    {
        public OrderExcelRow Source { get; } = source;

        public SalesChannel Channel { get; set; }

        public string? Error { get; set; }

        public string? DocumentNo { get; set; }

        public string? ImportedOrderNumber { get; set; }
    }
}
