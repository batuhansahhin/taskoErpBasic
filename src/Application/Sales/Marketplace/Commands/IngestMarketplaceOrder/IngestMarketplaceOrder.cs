using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Inventory;
using Tasko.Application.Sales.Campaigns;
using Tasko.Application.Sales.Marketplace;
using Tasko.Application.Inventory.StockEntries;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Exceptions;
using Tasko.Domain.Inventory;
using Tasko.Domain.Sales;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.Marketplace.Commands.IngestMarketplaceOrder;

[Authorize(Roles = RoleSets.Channels)]
public record IngestMarketplaceOrderCommand : IRequest<MarketplaceOrderResultDto>
{
    public string? OrderNumber { get; init; }

    public SalesChannel Channel { get; init; }

    public DateOnly? OrderDate { get; init; }

    public string CustomerName { get; init; } = string.Empty;

    public string? Phone { get; init; }

    public string? City { get; init; }

    public string? District { get; init; }

    public string? Address { get; init; }

    public string? CargoTrackingCode { get; init; }

    public MarketplaceOrderStatus? RemoteStatus { get; init; }

    public List<MarketplaceOrderLineInput> Lines { get; init; } = [];
}

public record MarketplaceOrderLineInput
{
    public string ExternalBarcode { get; init; } = string.Empty;

    public decimal Quantity { get; init; }

    public decimal? UnitPrice { get; init; }
}

public class MarketplaceOrderResultDto
{
    public int Id { get; init; }

    public string OrderNumber { get; init; } = string.Empty;

    public string DocumentNo { get; init; } = string.Empty;

    public decimal Total { get; init; }

    public decimal ShippingFee { get; init; }

    public decimal DiscountAmount { get; init; }

    public string? BankAccountInfo { get; init; }

    public MarketplaceOrderStatus Status { get; init; }

    public string? PaymentRedirectUrl { get; init; }

    public PaymentStatus PaymentStatus { get; init; }
}

public class IngestMarketplaceOrderCommandValidator : AbstractValidator<IngestMarketplaceOrderCommand>
{
    public IngestMarketplaceOrderCommandValidator()
    {
        RuleFor(command => command.Channel)
            .Must(channel => channel is SalesChannel.Trendyol or SalesChannel.Hepsiburada or SalesChannel.Ciceksepeti or SalesChannel.B2C)
            .WithMessage("Sipariş kanalı pazaryeri olmalı.");
        RuleFor(command => command.CustomerName)
            .NotEmpty()
            .WithMessage("Müşteri adı zorunludur.")
            .MaximumLength(200);
        RuleFor(command => command.OrderNumber).MaximumLength(64);
        RuleFor(command => command.Phone).MaximumLength(32);
        RuleFor(command => command.City).MaximumLength(80);
        RuleFor(command => command.District).MaximumLength(80);
        RuleFor(command => command.Address).MaximumLength(300);
        RuleFor(command => command.CargoTrackingCode).MaximumLength(64);
        RuleFor(command => command.Lines)
            .NotEmpty()
            .WithMessage("Sipariş satırı zorunludur.");
        RuleForEach(command => command.Lines).ChildRules(line =>
        {
            line.RuleFor(item => item.ExternalBarcode)
                .NotEmpty()
                .WithMessage("Pazaryeri barkodu zorunludur.");
            line.RuleFor(item => item.Quantity)
                .GreaterThan(0)
                .WithMessage("Miktar sıfırdan büyük olmalı.");
        });
    }
}

public class IngestMarketplaceOrderCommandHandler : IRequestHandler<IngestMarketplaceOrderCommand, MarketplaceOrderResultDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IMarketplaceStockQueue _marketplace;
    private readonly TimeProvider _timeProvider;

    public IngestMarketplaceOrderCommandHandler(
        IApplicationDbContext context,
        IMarketplaceStockQueue marketplace,
        TimeProvider timeProvider)
    {
        _context = context;
        _marketplace = marketplace;
        _timeProvider = timeProvider;
    }

    public async Task<MarketplaceOrderResultDto> Handle(IngestMarketplaceOrderCommand request, CancellationToken cancellationToken)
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
            prices = await _context.ProductChannelPrices
                .AsNoTracking()
                .Where(item => item.CompanyId == companyId
                    && item.IsActive
                    && cardIds.Contains(item.StockCardId)
                    && (item.Channel == SalesChannel.B2C || item.Channel == SalesChannel.Store))
                .ToListAsync(cancellationToken);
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
                ? prices.FirstOrDefault(item => item.StockCardId == card.Id && item.Channel == SalesChannel.B2C && item.SalePrice > 0)
                    ?? prices.FirstOrDefault(item => item.StockCardId == card.Id && item.Channel == SalesChannel.Store && item.SalePrice > 0)
                : prices.SingleOrDefault(item => item.StockCardId == card.Id);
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
                document.AddLine(card.Id, line.Quantity, balance?.AverageUnitCost ?? 0, unitPrice, profit.SealedDeduction, profit.NetProfit);
            }

            orderLines.Add(new MarketplaceOrderLine
            {
                StockCardId = card.Id,
                ExternalBarcode = barcode,
                Quantity = line.Quantity,
                UnitPrice = unitPrice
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
                    await MarketplaceFulfillment.PostAsync(_context, _marketplace, _timeProvider, companyId, document, mappings, ct, useTransaction: false);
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
            document.AddLine(item.ComponentStockCardId, quantity, unitCost, unitPrice, deduction, netProfit);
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
        var barcodes = existing.Lines.Select(line => line.ExternalBarcode).Distinct().ToList();
        var mappings = await _context.MarketplaceProductMappings
            .Where(item => item.CompanyId == companyId && item.Channel == existing.Channel && barcodes.Contains(item.ExternalBarcode))
            .ToListAsync(cancellationToken);
        try
        {
            await MarketplaceFulfillment.PostAsync(_context, _marketplace, _timeProvider, companyId, document, mappings, cancellationToken);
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

    private async Task RestoreStockAsync(MarketplaceOrder existing, int companyId, int warehouseId, CancellationToken cancellationToken)
    {
        if (existing.StockDocumentId is null)
        {
            existing.Status = MarketplaceOrderStatus.Cancelled;
            return;
        }

        var sourceLines = await _context.StockDocumentLines
            .Where(line => line.StockDocumentId == existing.StockDocumentId)
            .ToListAsync(cancellationToken);
        if (sourceLines.Count == 0)
        {
            existing.Status = MarketplaceOrderStatus.Cancelled;
            return;
        }

        var documentNo = await DocumentNumbers.NextAsync(_context, companyId, StockDocumentType.ReturnIn, cancellationToken);
        var today = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);
        var document = StockDocument.CreateDraft(
            companyId,
            StockDocumentType.ReturnIn,
            documentNo,
            today,
            warehouseId,
            $"Pazaryeri iptal {existing.Channel} {existing.OrderNumber}");
        foreach (var line in sourceLines)
        {
            document.AddLine(line.StockCardId, line.Quantity, line.UnitCost);
        }

        var orderLines = await _context.MarketplaceOrderLines
            .Where(line => line.MarketplaceOrderId == existing.Id)
            .ToListAsync(cancellationToken);
        var barcodes = orderLines.Select(line => line.ExternalBarcode).Distinct().ToList();
        var mappings = await _context.MarketplaceProductMappings
            .Where(item => item.CompanyId == companyId && item.Channel == existing.Channel && barcodes.Contains(item.ExternalBarcode))
            .ToListAsync(cancellationToken);
        _context.StockDocuments.Add(document);
        try
        {
            await _context.ExecuteInTransactionAsync(async ct =>
            {
            existing.Status = MarketplaceOrderStatus.Cancelled;
            await _context.SaveChangesAsync(ct);
            var posting = document.Post(DocumentPostingRules.For(document.DocumentType), _timeProvider.GetUtcNow());
            _context.StockLedgerEntries.AddRange(posting.StockEntries);
            var balances = await StockBalanceBook.ApplyAsync(_context, document, posting, ct);
            foreach (var balance in balances.GroupBy(item => item.StockCardId).Select(group => group.Last()))
            {
                _marketplace.QueueStock(companyId, balance.WarehouseId, balance.StockCardId, balance.Quantity);
            }

            foreach (var mapping in mappings)
            {
                mapping.SyncStatus = MarketplaceSyncStatus.Queued;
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
