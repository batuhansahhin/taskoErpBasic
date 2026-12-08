using Tasko.Application.Common.Security;
using System.Text.Json.Serialization;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Inventory;
using Tasko.Application.Inventory.StockEntries;
using Tasko.Application.Parties;
using Tasko.Application.Sales.B2B.Queries.GetB2BCatalog;
using Tasko.Application.Sales.Storefront;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Exceptions;
using Tasko.Domain.Inventory;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.B2B.Commands.PlaceB2BOrder;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum B2BPaymentType
{
    OpenAccount = 1,

    Transfer = 2
}

[PortalAuthorize(PortalAudience.Dealer)]
public record PlaceB2BOrderCommand : IRequest<B2BOrderResultDto>
{
    public B2BPaymentType PaymentType { get; init; }

    public List<B2BOrderLine> Lines { get; init; } = [];
}

public record B2BOrderLine
{
    public int ProductId { get; init; }

    public decimal Quantity { get; init; }
}

public class B2BOrderResultDto
{
    public int Id { get; init; }

    public string DocumentNo { get; init; } = string.Empty;

    public decimal Total { get; init; }

    public decimal CurrentBalance { get; init; }
}

public class PlaceB2BOrderCommandValidator : AbstractValidator<PlaceB2BOrderCommand>
{
    public PlaceB2BOrderCommandValidator()
    {
        RuleFor(command => command.PaymentType).IsInEnum().WithMessage("Ödeme tipi Açık Hesap veya Havale/EFT olmalı.");
        RuleFor(command => command.Lines).NotEmpty().WithMessage("Sepet boş olamaz.");
        RuleForEach(command => command.Lines).ChildRules(line =>
        {
            line.RuleFor(item => item.ProductId).GreaterThan(0);
            line.RuleFor(item => item.Quantity).GreaterThan(0).WithMessage("Miktar sıfırdan büyük olmalı.");
        });
    }
}

public class PlaceB2BOrderCommandHandler : IRequestHandler<PlaceB2BOrderCommand, B2BOrderResultDto>
{
    private readonly IPortalUser _portal;
    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _timeProvider;

    public PlaceB2BOrderCommandHandler(IApplicationDbContext context, TimeProvider timeProvider, IPortalUser portal)
    {
        _portal = portal;
        _context = context;
        _timeProvider = timeProvider;
    }

    public async Task<B2BOrderResultDto> Handle(PlaceB2BOrderCommand request, CancellationToken cancellationToken)
    {
        var customer = await B2BDealers.RequireAsync(_context, _portal.DealerCustomerId, cancellationToken);
        if (!customer.IsActive)
        {
            throw new ValidationException([new ValidationFailure(nameof(PlaceB2BOrderCommand), "Pasif müşteriye satış yazılamaz.")]);
        }

        var companyId = customer.CompanyId;
        var today = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);
        var warehouse = await _context.Warehouses
            .Where(item => item.CompanyId == companyId)
            .OrderBy(item => item.Code)
            .FirstOrDefaultAsync(cancellationToken);
        if (warehouse is null)
        {
            throw new ValidationException([new ValidationFailure("warehouse", "Depo yok.")]);
        }

        var requested = request.Lines
            .GroupBy(line => line.ProductId)
            .Select(group => new B2BOrderLine { ProductId = group.Key, Quantity = group.Sum(line => line.Quantity) })
            .ToList();
        var ids = requested.Select(line => line.ProductId).ToList();
        var cards = await _context.StockCards
            .Where(card => card.CompanyId == companyId && ids.Contains(card.Id) && card.IsActive && card.IsPublishedOnB2B)
            .ToListAsync(cancellationToken);
        if (cards.Count != ids.Count)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Lines), "Ürün toptan satışta yok.")]);
        }

        var snapshot = await B2BStock.LoadAsync(_context, cards, cancellationToken);
        decimal total = 0;
        foreach (var line in requested)
        {
            var card = cards.Single(item => item.Id == line.ProductId);
            var minimum = card.B2BMinOrderQuantity < 1 ? 1 : card.B2BMinOrderQuantity;
            if (line.Quantity < minimum)
            {
                throw new ValidationException([new ValidationFailure(nameof(request.Lines), $"{card.Name} için minimum sipariş adedi {minimum}.")]);
            }

            var onHand = StorefrontCatalog.Quantity(card, snapshot.WarehouseId, snapshot.Balances, snapshot.Recipe);
            if (line.Quantity > onHand)
            {
                throw new ValidationException([new ValidationFailure(nameof(request.Lines), "Satılabilir stok yetersiz.")]);
            }

            if (card.B2BWholesalePrice <= 0)
            {
                throw new ValidationException([new ValidationFailure(nameof(request.Lines), $"{card.Name} için toptan fiyat yok.")]);
            }

            total += line.Quantity * card.B2BWholesalePrice;
        }

        if (request.PaymentType == B2BPaymentType.OpenAccount)
        {
            var balance = await CustomerBalances.OfAsync(_context, companyId, customer.Id, cancellationToken);
            if (balance + total > customer.CreditLimit)
            {
                throw new ValidationException([new ValidationFailure(nameof(request.PaymentType), "Açık hesap limiti aşılıyor.")]);
            }
        }

        var documentNo = await DocumentNumbers.NextAsync(_context, companyId, StockDocumentType.B2BSale, cancellationToken);
        var document = StockDocument.CreateDraft(
            companyId,
            StockDocumentType.B2BSale,
            documentNo,
            today,
            warehouse.Id,
            request.PaymentType == B2BPaymentType.OpenAccount
                ? $"B2B {customer.Code} / Açık hesap"
                : $"B2B {customer.Code} / Havale-EFT");
        foreach (var line in requested)
        {
            var card = cards.Single(item => item.Id == line.ProductId);
            await AddLinesAsync(document, card, line.Quantity, companyId, warehouse.Id, cancellationToken);
        }

        document.AddPayment(
            request.PaymentType == B2BPaymentType.OpenAccount ? PaymentMethod.Credit : PaymentMethod.Transfer,
            total);
        _context.StockDocuments.Add(document);

        try
        {
            await _context.ExecuteInTransactionAsync(async ct =>
            {
                if (request.PaymentType == B2BPaymentType.OpenAccount)
                {
                    var balance = await CustomerBalances.OfAsync(_context, companyId, customer.Id, ct);
                    if (balance + total > customer.CreditLimit)
                    {
                        throw new ValidationException([new ValidationFailure(nameof(request.PaymentType), "Açık hesap limiti aşılıyor.")]);
                    }
                }

                await _context.SaveChangesAsync(ct);
                var posting = document.Post(DocumentPostingRules.For(document.DocumentType), _timeProvider.GetUtcNow());
                _context.StockLedgerEntries.AddRange(posting.StockEntries);
                var balances = await StockBalanceBook.ApplyAsync(_context, document, posting, ct);
                foreach (var balance in balances)
                {
                    _context.MarketplaceStockSyncs.Add(new MarketplaceStockSync
                    {
                        CompanyId = companyId,
                        StockCardId = balance.StockCardId,
                        WarehouseId = balance.WarehouseId,
                        Quantity = balance.Quantity,
                        Status = MarketplaceStockSync.Queued
                    });
                }

                if (request.PaymentType == B2BPaymentType.OpenAccount)
                {
                    _context.CustomerLedgerEntries.Add(new CustomerLedgerEntry
                    {
                        CompanyId = companyId,
                        CustomerId = customer.Id,
                        EntryType = CustomerLedgerEntryType.CreditSale,
                        TransactionDate = today,
                        Amount = total,
                        PaymentMethod = PaymentMethod.Credit,
                        StockDocumentId = document.Id,
                        DocumentNo = document.DocumentNo,
                        Note = document.DocumentNo
                    });
                }

                await _context.SaveChangesAsync(ct);
            }, cancellationToken);
        }
        catch (DocumentPostingException ex)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Lines), ex.Message)]);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Lines), "Stok başka bir işlemle değişti. Yeniden deneyin.")]);
        }

        var current = await CustomerBalances.OfAsync(_context, companyId, customer.Id, cancellationToken);
        return new B2BOrderResultDto
        {
            Id = document.Id,
            DocumentNo = document.DocumentNo,
            Total = total,
            CurrentBalance = current
        };
    }

    private async Task AddLinesAsync(
        StockDocument document,
        StockCard card,
        decimal quantity,
        int companyId,
        int warehouseId,
        CancellationToken cancellationToken)
    {
        if (!card.IsBundle)
        {
            var cost = await _context.StockBalances.AsNoTracking()
                .Where(item => item.CompanyId == companyId && item.WarehouseId == warehouseId && item.StockCardId == card.Id)
                .Select(item => item.AverageUnitCost)
                .FirstOrDefaultAsync(cancellationToken);
            document.AddLine(card.Id, quantity, cost, card.B2BWholesalePrice);
            return;
        }

        var recipe = await _context.ProductBundleItems.AsNoTracking()
            .Where(item => item.BundleStockCardId == card.Id)
            .OrderBy(item => item.Id)
            .ToListAsync(cancellationToken);
        if (recipe.Count == 0)
        {
            throw new ValidationException([new ValidationFailure(nameof(PlaceB2BOrderCommand.Lines), $"{card.Name} reçetesi yok.")]);
        }

        var componentIds = recipe.Select(item => item.ComponentStockCardId).ToList();
        var balances = await _context.StockBalances.AsNoTracking()
            .Where(item => item.CompanyId == companyId && item.WarehouseId == warehouseId && componentIds.Contains(item.StockCardId))
            .ToListAsync(cancellationToken);
        var saleTotal = quantity * card.B2BWholesalePrice;
        for (var index = 0; index < recipe.Count; index++)
        {
            var item = recipe[index];
            var componentQuantity = quantity * item.Quantity;
            var unitCost = balances.SingleOrDefault(balance => balance.StockCardId == item.ComponentStockCardId)?.AverageUnitCost ?? 0;
            var unitPrice = index == 0 && componentQuantity > 0 ? saleTotal / componentQuantity : 0;
            document.AddLine(item.ComponentStockCardId, componentQuantity, unitCost, unitPrice);
        }
    }
}
