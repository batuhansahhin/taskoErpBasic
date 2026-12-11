using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Inventory;
using Tasko.Application.Sales.Campaigns;
using Tasko.Application.Sales.Marketplace;
using Tasko.Application.Inventory.StockEntries;
using Tasko.Application.Finance.FinanceDocuments;
using Tasko.Application.Parties;
using Tasko.Application.Parties.Customers;
using Tasko.Application.Sales.ChannelSales;
using Tasko.Application.Sales.Returns;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Exceptions;
using Tasko.Domain.Inventory;
using Tasko.Domain.Sales;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.Marketplace.Commands.IngestMarketplaceOrder;

/// <summary>
/// Pazaryeri/vitrin siparişini stok, kampanya ve sipariş kaydına işleyen tek yol.
/// MediatR handler'ı, vitrin handler'ları ve arka plan senkronu bu servisi paylaşır; böylece
/// handler'lar birbirini enjekte etmez ve rol kontrolü yalnızca panelden gelen çağrıda uygulanır.
/// </summary>
public interface IMarketplaceOrderIngestion
{
    Task<MarketplaceOrderResultDto> IngestAsync(IngestMarketplaceOrderCommand request, CancellationToken cancellationToken);
}

public class MarketplaceOrderIngestion : IMarketplaceOrderIngestion
{
    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _timeProvider;
    private readonly IStockPostingService _stockPosting;
    private readonly IPartyLedgerService _ledger;
    private readonly IFinancePostingService _financePosting;

    public MarketplaceOrderIngestion(
        IApplicationDbContext context,
        TimeProvider timeProvider,
        IStockPostingService stockPosting,
        IPartyLedgerService ledger,
        IFinancePostingService financePosting)
    {
        _context = context;
        _timeProvider = timeProvider;
        _stockPosting = stockPosting;
        _ledger = ledger;
        _financePosting = financePosting;
    }

    public async Task<MarketplaceOrderResultDto> IngestAsync(IngestMarketplaceOrderCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var today = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);
        var warehouse = await _context.Warehouses
            .Where(item => item.CompanyId == companyId)
            .OrderBy(item => item.Code)
            .FirstOrDefaultAsync(cancellationToken);
        if (warehouse is null)
        {
            throw new ValidationException([new ValidationFailure("warehouse", "Depo yok.")]);
        }

        var orderNumber = string.IsNullOrWhiteSpace(request.OrderNumber)
            ? $"SIM-{_timeProvider.GetUtcNow().UtcDateTime:yyyyMMddHHmmssfff}"
            : request.OrderNumber.Trim();
        var existing = await _context.MarketplaceOrders
            .Include(item => item.StockDocument!)
            .ThenInclude(document => document.Lines)
            .Include(item => item.Lines)
            .SingleOrDefaultAsync(item => item.CompanyId == companyId && item.Channel == request.Channel && item.OrderNumber == orderNumber, cancellationToken);
        if (existing is not null)
        {
            return await UpdateExistingAsync(existing, request, companyId, warehouse.Id, cancellationToken);
        }

        if (request.RemoteStatus == MarketplaceOrderStatus.Cancelled)
        {
            return new MarketplaceOrderResultDto
            {
                OrderNumber = orderNumber,
                Status = MarketplaceOrderStatus.Cancelled
            };
        }

        var barcodes = request.Lines.Select(line => line.ExternalBarcode.Trim()).Where(barcode => barcode.Length > 0).Distinct().ToList();
        List<MarketplaceProductMapping> mappings;
        Dictionary<string, StockCard> resolved;
        List<ProductChannelPrice> prices;
        List<Campaign> b2cCampaigns = [];
        Dictionary<int, decimal> b2cOnHand = [];
        if (request.Channel == SalesChannel.B2C)
        {
            var published = await _context.StockCards
                .Where(item => item.CompanyId == companyId && item.IsActive && item.IsPublishedOnB2C)
                .ToListAsync(cancellationToken);
            resolved = new Dictionary<string, StockCard>(StringComparer.OrdinalIgnoreCase);
            var missing = new List<string>();
            foreach (var barcode in barcodes)
            {
                var card = published.FirstOrDefault(item =>
                    string.Equals(item.Slug, barcode, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(item.Barcode, barcode, StringComparison.OrdinalIgnoreCase));
                if (card is null)
                {
                    missing.Add(barcode);
                }
                else
                {
                    resolved[barcode] = card;
                }
            }

            if (missing.Count > 0)
            {
                throw new ValidationException([new ValidationFailure(nameof(request.Lines), $"Ürün vitrinde yok: {string.Join(", ", missing)}")]);
            }

            mappings = [];
            var cardIds = resolved.Values.Select(item => item.Id).Distinct().ToList();
            prices = [];
            b2cCampaigns = await CampaignCatalog.LoadActiveAsync(
                _context,
                companyId,
                CampaignChannelScope.B2COnly,
                _timeProvider.GetUtcNow(),
                cancellationToken);
            b2cOnHand = await CampaignCatalog.OnHandByCardAsync(_context, companyId, cardIds, cancellationToken);
        }
        else
        {
            var match = await OrderBarcodes.MatchAsync(_context, companyId, request.Channel, barcodes, cancellationToken);
            mappings = match.Mappings;
            if (match.Missing.Count > 0)
            {
                throw new ValidationException([new ValidationFailure(nameof(request.Lines), $"Barkod eşleşmedi: {string.Join(", ", match.Missing)}")]);
            }

            resolved = match.Resolved;
            var cardIds = resolved.Values.Select(item => item.Id).Distinct().ToList();
            prices = await _context.ProductChannelPrices
                .AsNoTracking()
                .Where(item => item.CompanyId == companyId && item.Channel == request.Channel && item.IsActive && cardIds.Contains(item.StockCardId))
                .ToListAsync(cancellationToken);
        }

        var documentNo = await DocumentNumbers.NextAsync(_context, companyId, StockDocumentType.MarketplaceSale, cancellationToken);
        var document = StockDocument.CreateDraft(
            companyId,
            StockDocumentType.MarketplaceSale,
            documentNo,
            today,
            warehouse.Id,
            Describe(request, orderNumber));
        var orderLines = new List<MarketplaceOrderLine>();

        foreach (var line in request.Lines)
        {
            var barcode = line.ExternalBarcode.Trim();
            var card = resolved[barcode];
            var channel = request.Channel == SalesChannel.B2C
                ? null
                : prices.SingleOrDefault(item => item.StockCardId == card.Id);
            var cardPrice = request.Channel == SalesChannel.B2C
                ? CardPrices.Web(card)
                : CardPrices.Marketplace(channel?.SalePrice, card);
            if (cardPrice > 0 && (channel is null || channel.SalePrice <= 0))
            {
                channel ??= new ProductChannelPrice { VatRate = card.SalesVatRate };
                channel.SalePrice = cardPrice;
            }

            if (line.UnitPrice is > 0)
            {
                channel ??= new ProductChannelPrice { SalePrice = line.UnitPrice.Value, VatRate = card.SalesVatRate };
                channel.SalePrice = line.UnitPrice.Value;
            }

            if (channel is null || channel.SalePrice <= 0)
            {
                throw new ValidationException([new ValidationFailure(nameof(request.Lines), $"{card.Name} için kanal satış fiyatı yok.")]);
            }

            var unitPrice = channel.SalePrice;
            if (request.Channel == SalesChannel.B2C && line.UnitPrice is not > 0)
            {
                unitPrice = CampaignPricing.ApplyBest(
                    channel.SalePrice,
                    card,
                    b2cCampaigns,
                    b2cOnHand,
                    _timeProvider.GetUtcNow(),
                    CampaignChannelScope.B2COnly).SalePrice;
                channel = new ProductChannelPrice
                {
                    SalePrice = unitPrice,
                    VatRate = channel.VatRate,
                    CommissionRate = channel.CommissionRate,
                    PackagingCost = channel.PackagingCost,
                    WithholdingTaxRate = channel.WithholdingTaxRate
                };
            }

            if (card.IsBundle)
            {
                await AddBundleLinesAsync(document, card, line.Quantity, channel, companyId, warehouse.Id, cancellationToken);
            }
            else
            {
                var balance = await _context.StockBalances
                    .AsNoTracking()
                    .SingleOrDefaultAsync(item => item.CompanyId == companyId
                        && item.WarehouseId == warehouse.Id
                        && item.StockCardId == card.Id, cancellationToken);
                var profit = Quote(channel, balance?.AverageUnitCost ?? 0, line.Quantity);
                // KDV oranı kanal fiyatından (yoksa kart satış KDV'si) satıra yazılır; e-arşiv faturası bu orandan kesilir.
                document.AddLine(card.Id, line.Quantity, balance?.AverageUnitCost ?? 0, unitPrice, profit.SealedDeduction, profit.NetProfit, vatRate: channel.VatRate);
            }

            orderLines.Add(new MarketplaceOrderLine
            {
                StockCardId = card.Id,
                ExternalBarcode = barcode,
                Quantity = line.Quantity,
                UnitPrice = unitPrice,
                SettlementDeduction = MarketplaceCustomer.IsMarketplace(request.Channel) ? Withheld(channel, line.Quantity) : 0m
            });
        }

        await MarketplaceFulfillment.EnsureAvailableAsync(
            _context,
            companyId,
            warehouse.Id,
            document.Lines.GroupBy(line => line.StockCardId).ToDictionary(group => group.Key, group => group.Sum(line => line.Quantity)),
            cancellationToken);

        var order = new MarketplaceOrder
        {
            CompanyId = companyId,
            OrderNumber = orderNumber,
            Channel = request.Channel,
            OrderDate = request.OrderDate ?? today,
            CustomerName = request.CustomerName.Trim(),
            City = BlankToNull(request.City),
            District = BlankToNull(request.District),
            CargoTrackingCode = BlankToNull(request.CargoTrackingCode),
            Phone = BlankToNull(request.Phone),
            Status = request.RemoteStatus ?? MarketplaceOrderStatus.New,
            Lines = orderLines
        };

        _context.StockDocuments.Add(document);
        var shipNow = MarketplaceFulfillment.ShipsOnArrival(request.Channel, request.RemoteStatus);
        try
        {
            if (shipNow)
            {
                await _context.ExecuteInTransactionAsync(async ct =>
                {
                    await _context.SaveChangesAsync(ct);
                    order.StockDocumentId = document.Id;
                    _context.MarketplaceOrders.Add(order);
                    await MarketplaceFulfillment.PostAsync(_context, _stockPosting, _ledger, _financePosting, order, document, _timeProvider.GetUtcNow(), ct, useTransaction: false);
                }, cancellationToken);
            }
            else
            {
                await _context.SaveChangesAsync(cancellationToken);
                order.StockDocumentId = document.Id;
                _context.MarketplaceOrders.Add(order);
                await _context.SaveChangesAsync(cancellationToken);
            }
        }
        catch (DocumentPostingException ex)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Lines), ex.Message)]);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Lines), "Stok başka bir işlemle değişti. Yeniden deneyin.")]);
        }

        return new MarketplaceOrderResultDto
        {
            Id = order.Id,
            OrderNumber = order.OrderNumber,
            DocumentNo = document.DocumentNo,
            Total = orderLines.Sum(line => line.Quantity * line.UnitPrice),
            Status = order.Status
        };
    }

    private async Task AddBundleLinesAsync(
        StockDocument document,
        StockCard bundle,
        decimal setQuantity,
        ProductChannelPrice channel,
        int companyId,
        int warehouseId,
        CancellationToken cancellationToken)
    {
        var recipe = await _context.ProductBundleItems
            .AsNoTracking()
            .Where(item => item.BundleStockCardId == bundle.Id)
            .OrderBy(item => item.Id)
            .ToListAsync(cancellationToken);
        if (recipe.Count == 0)
        {
            throw new ValidationException([new ValidationFailure(nameof(IngestMarketplaceOrderCommand.Lines), $"{bundle.Name} reçetesi yok.")]);
        }

        var componentIds = recipe.Select(item => item.ComponentStockCardId).ToList();
        var balances = await _context.StockBalances
            .AsNoTracking()
            .Where(item => item.CompanyId == companyId && item.WarehouseId == warehouseId && componentIds.Contains(item.StockCardId))
            .ToListAsync(cancellationToken);
        var costPerSet = recipe.Sum(item => item.Quantity * (balances.SingleOrDefault(balance => balance.StockCardId == item.ComponentStockCardId)?.AverageUnitCost ?? 0));
        var profit = Quote(channel, costPerSet, setQuantity);
        var saleTotal = setQuantity * channel.SalePrice;
        for (var index = 0; index < recipe.Count; index++)
        {
            var item = recipe[index];
            var quantity = setQuantity * item.Quantity;
            var unitCost = balances.SingleOrDefault(balance => balance.StockCardId == item.ComponentStockCardId)?.AverageUnitCost ?? 0;
            var unitPrice = index == 0 ? saleTotal / quantity : 0;
            var deduction = index == 0 ? profit.SealedDeduction : 0;
            var netProfit = index == 0 ? profit.NetProfit : 0;
            document.AddLine(item.ComponentStockCardId, quantity, unitCost, unitPrice, deduction, netProfit, vatRate: channel.VatRate);
        }
    }

    private async Task<MarketplaceOrderResultDto> UpdateExistingAsync(
        MarketplaceOrder existing,
        IngestMarketplaceOrderCommand request,
        int companyId,
        int warehouseId,
        CancellationToken cancellationToken)
    {
        var incoming = request.RemoteStatus ?? existing.Status;
        if (existing.Status != MarketplaceOrderStatus.Cancelled)
        {
            if (incoming == MarketplaceOrderStatus.Cancelled)
            {
                if (existing.StockDocument is { Status: DocumentStatus.Posted })
                {
                    await RestoreStockAsync(existing, companyId, warehouseId, cancellationToken);
                }
                else
                {
                    await MarketplaceFulfillment.DiscardDraftAsync(_context, existing, cancellationToken);
                }
            }
            else if (incoming == MarketplaceOrderStatus.Shipped && existing.StockDocument is { Status: DocumentStatus.Draft })
            {
                await ShipAsync(existing, companyId, cancellationToken);
                existing.Status = MarketplaceOrderStatus.Shipped;
            }
            else if (Rank(incoming) > Rank(existing.Status))
            {
                existing.Status = incoming;
            }
        }

        if (!string.IsNullOrWhiteSpace(request.CustomerName))
        {
            existing.CustomerName = request.CustomerName.Trim();
        }

        existing.City = BlankToNull(request.City) ?? existing.City;
        existing.District = BlankToNull(request.District) ?? existing.District;
        existing.CargoTrackingCode = BlankToNull(request.CargoTrackingCode) ?? existing.CargoTrackingCode;
        if (request.OrderDate is not null)
        {
            existing.OrderDate = request.OrderDate.Value;
        }

        await _context.SaveChangesAsync(cancellationToken);
        return new MarketplaceOrderResultDto
        {
            Id = existing.Id,
            OrderNumber = existing.OrderNumber,
            DocumentNo = existing.StockDocument?.DocumentNo ?? string.Empty,
            Total = existing.Lines.Sum(line => line.Quantity * line.UnitPrice),
            Status = existing.Status
        };
    }

    private async Task ShipAsync(MarketplaceOrder existing, int companyId, CancellationToken cancellationToken)
    {
        var document = existing.StockDocument ?? throw new ValidationException([new ValidationFailure(nameof(IngestMarketplaceOrderCommand.OrderNumber), "Sipariş belgesi yok.")]);
        try
        {
            await MarketplaceFulfillment.PostAsync(_context, _stockPosting, _ledger, _financePosting, existing, document, _timeProvider.GetUtcNow(), cancellationToken);
        }
        catch (DocumentPostingException ex)
        {
            throw new ValidationException([new ValidationFailure(nameof(IngestMarketplaceOrderCommand.Lines), ex.Message)]);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ValidationException([new ValidationFailure(nameof(IngestMarketplaceOrderCommand.Lines), "Stok başka bir işlemle değişti. Yeniden deneyin.")]);
        }
    }

    /// <summary>
    /// Kargodan sonra gelen iptal (Sprint 9.1): satışın iade edilmemiş kalanı satış belgesine bağlı tek iade fişiyle
    /// stoğa döner, müşteriye iade alacağı yazılır ve pazaryeri kesintisi geri döner.
    /// </summary>
    private async Task RestoreStockAsync(MarketplaceOrder existing, int companyId, int warehouseId, CancellationToken cancellationToken)
    {
        if (existing.StockDocumentId is not int saleId)
        {
            existing.Status = MarketplaceOrderStatus.Cancelled;
            return;
        }

        try
        {
            await _context.ExecuteInTransactionAsync(async ct =>
            {
                existing.Status = MarketplaceOrderStatus.Cancelled;
                await _context.SaveChangesAsync(ct);
                var source = await SaleReturnPosting.LoadAsync(_context, companyId, saleId, ct);
                var remaining = source.Lines
                    .Where(line => line.Remaining > 0)
                    .Select(line => new SaleReturnLineInput { StockCardId = line.StockCardId, Quantity = line.Remaining })
                    .ToList();
                if (remaining.Count > 0)
                {
                    // Kuyruk ve eşleme durumu StockPostingService içinde güncellenir (Sprint 8.2).
                    await SaleReturnPosting.PostAsync(
                        _context, _stockPosting, _ledger, _financePosting, source, remaining, warehouseId, isDamaged: false,
                        DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime),
                        $"Pazaryeri iptal {existing.Channel} {existing.OrderNumber}", ct);
                }

                await _context.SaveChangesAsync(ct);
            }, cancellationToken);
        }
        catch (DocumentPostingException ex)
        {
            throw new ValidationException([new ValidationFailure(nameof(IngestMarketplaceOrderCommand.Lines), ex.Message)]);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ValidationException([new ValidationFailure(nameof(IngestMarketplaceOrderCommand.Lines), "Stok başka bir işlemle değişti. Yeniden deneyin.")]);
        }
    }

    private static int Rank(MarketplaceOrderStatus status) => status switch
    {
        MarketplaceOrderStatus.New => 1,
        MarketplaceOrderStatus.Packed => 2,
        MarketplaceOrderStatus.Shipped => 3,
        _ => 0
    };

    private static NetProfitBreakdown Quote(ProductChannelPrice channel, decimal unitCost, decimal quantity)
    {
        return NetProfitCalculator.Calculate(new NetProfitRequest(
            channel.SalePrice,
            unitCost,
            channel.VatRate,
            channel.CommissionRate,
            channel.OutgoingShippingCost,
            channel.ReturnShippingCost,
            channel.ExtraLogisticsFee,
            channel.PackagingCost,
            channel.PlatformServiceFee,
            channel.WithholdingTaxRate,
            channel.AdCostRate,
            channel.EstimatedReturnRate,
            channel.DamageLossRate)).ForQuantity(quantity);
    }

    /// <summary>Sprint 8.3: pazaryerinin bu satırdan keseceği tutar (kanal ayarından, kuruşa yuvarlı).</summary>
    private static decimal Withheld(ProductChannelPrice channel, decimal quantity)
    {
        var perUnit = NetProfitCalculator.MarketplaceWithheld(new NetProfitRequest(
            channel.SalePrice,
            0m,
            channel.VatRate,
            channel.CommissionRate,
            channel.OutgoingShippingCost,
            channel.ReturnShippingCost,
            channel.ExtraLogisticsFee,
            channel.PackagingCost,
            channel.PlatformServiceFee,
            channel.WithholdingTaxRate,
            channel.AdCostRate,
            channel.EstimatedReturnRate,
            channel.DamageLossRate));
        return decimal.Round(perUnit * quantity, 2, MidpointRounding.AwayFromZero);
    }

    private static string? BlankToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string Describe(IngestMarketplaceOrderCommand request, string orderNumber)
    {
        var note = $"{request.Channel} {orderNumber}";
        if (!string.IsNullOrWhiteSpace(request.Phone))
        {
            note += $" / {request.Phone.Trim()}";
        }

        if (!string.IsNullOrWhiteSpace(request.Address))
        {
            note += $" / {request.Address.Trim()}";
        }

        return note.Length <= 500 ? note : note[..500];
    }
}
