using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Inventory.StockEntries;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Exceptions;
using Tasko.Domain.Inventory;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Inventory.StockAdjustments;

public class StockMovementResultDto
{
    public int? DocumentId { get; init; }

    public string? DocumentNo { get; init; }

    public StockDocumentType? DocumentType { get; init; }

    public decimal AvailableQuantity { get; init; }

    public decimal UnitCost { get; init; }

    public long RowVersion { get; init; }
}

internal static class StockAdjustment
{
    public static async Task<StockCard> ResolveCardAsync(
        IApplicationDbContext context,
        int companyId,
        int? stockCardId,
        string? barcode,
        CancellationToken cancellationToken)
    {
        if (stockCardId is > 0)
        {
            var selected = await context.StockCards
                .SingleOrDefaultAsync(card => card.Id == stockCardId && card.CompanyId == companyId && card.IsActive, cancellationToken);
            if (selected is null)
            {
                throw new ValidationException([new ValidationFailure(nameof(stockCardId), "Ürün bulunamadı.")]);
            }

            return RequireStockTracked(selected, nameof(stockCardId));
        }

        var code = barcode?.Trim();
        if (string.IsNullOrEmpty(code))
        {
            throw new ValidationException([new ValidationFailure(nameof(barcode), "Barkod veya ürün seçin.")]);
        }

        var normalized = code.ToLower();
        var card = await context.StockCards
            .Where(item => item.CompanyId == companyId
                && item.IsActive
                && item.Barcode != null
                && item.Barcode.ToLower() == normalized)
            .OrderBy(item => item.Code)
            .FirstOrDefaultAsync(cancellationToken);

        if (card is not null)
        {
            return RequireStockTracked(card, nameof(barcode));
        }

        var extraId = await context.StockCardBarcodes
            .Where(item => item.CompanyId == companyId && item.Barcode.ToLower() == normalized)
            .Select(item => item.StockCardId)
            .FirstOrDefaultAsync(cancellationToken);

        card = await context.StockCards
            .SingleOrDefaultAsync(item => item.Id == extraId && item.CompanyId == companyId && item.IsActive, cancellationToken);

        if (card is null)
        {
            throw new ValidationException([new ValidationFailure(nameof(barcode), "Barkod bulunamadı.")]);
        }

        return RequireStockTracked(card, nameof(barcode));
    }

    public static StockCard RequireStockTracked(StockCard card, string field)
    {
        if (!StockCardKinds.TracksStock(card.CardType))
        {
            throw new ValidationException([new ValidationFailure(field, StockCardKinds.ServiceNotAllowedMessage)]);
        }

        return card;
    }

    public static async Task RequireWarehouseAsync(
        IApplicationDbContext context,
        int companyId,
        int warehouseId,
        CancellationToken cancellationToken)
    {
        var exists = await context.Warehouses
            .AnyAsync(item => item.Id == warehouseId && item.CompanyId == companyId, cancellationToken);
        if (!exists)
        {
            throw new ValidationException([new ValidationFailure(nameof(warehouseId), "Depo bulunamadı.")]);
        }
    }

    /// <summary>Sayım fazlası depo ortalama maliyetiyle girer; ortalama 0 ise kartın alış fiyatı kullanılır.</summary>
    public static decimal CountSurplusUnitCost(decimal averageUnitCost, StockCard card)
        => averageUnitCost > 0 ? averageUnitCost : card.PurchasePrice;

    public static async Task<StockMovementResultDto> SaveDraftAsync(
        IApplicationDbContext context,
        TimeProvider time,
        int companyId,
        int warehouseId,
        StockCard card,
        decimal quantity,
        StockDocumentType documentType,
        int? movementSign,
        string description,
        decimal unitPrice,
        Customer? customer,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        var balance = await context.StockBalances
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.CompanyId == companyId
                && item.WarehouseId == warehouseId
                && item.StockCardId == card.Id, cancellationToken);
        var unitCost = documentType == StockDocumentType.CountDiff && movementSign == 1
            ? CountSurplusUnitCost(balance?.AverageUnitCost ?? 0m, card)
            : balance?.AverageUnitCost ?? 0m;
        var documentNo = await DocumentNumbers.NextAsync(context, companyId, documentType, cancellationToken);
        var document = StockDocument.CreateDraft(
            companyId,
            documentType,
            documentNo,
            today,
            warehouseId,
            description);
        document.MovementSign = movementSign;
        document.CustomerId = customer?.Id;
        document.PartyAddressText = customer?.DocumentAddress(PartyAddressType.Delivery);
        document.AddLine(card.Id, quantity, unitCost, unitPrice, movementSign: movementSign is 1 or -1 ? movementSign : null);
        context.StockDocuments.Add(document);
        await context.SaveChangesAsync(cancellationToken);

        return new StockMovementResultDto
        {
            DocumentId = document.Id,
            DocumentNo = document.DocumentNo,
            DocumentType = document.DocumentType,
            AvailableQuantity = balance?.Quantity ?? 0m,
            UnitCost = unitCost,
            RowVersion = balance?.RowVersion ?? 0
        };
    }

    public static async Task<Customer?> CreditCustomerAsync(
        IApplicationDbContext context,
        int companyId,
        int? customerId,
        decimal unitPrice,
        CancellationToken cancellationToken)
    {
        if (customerId is not > 0)
        {
            return null;
        }

        var customer = await context.Customers
            .SingleOrDefaultAsync(item => item.Id == customerId && item.CompanyId == companyId, cancellationToken);
        if (customer is null)
        {
            throw new ValidationException([new ValidationFailure(nameof(customerId), "Müşteri bulunamadı.")]);
        }

        if (unitPrice <= 0)
        {
            throw new ValidationException([new ValidationFailure(nameof(unitPrice), "Veresiye iadesi için satış fiyatı girin.")]);
        }

        return customer;
    }

    public static async Task<StockMovementResultDto> CurrentAsync(
        IApplicationDbContext context,
        int companyId,
        int warehouseId,
        int stockCardId,
        CancellationToken cancellationToken)
    {
        var balance = await context.StockBalances
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.CompanyId == companyId
                && item.WarehouseId == warehouseId
                && item.StockCardId == stockCardId, cancellationToken);

        return new StockMovementResultDto
        {
            AvailableQuantity = balance?.Quantity ?? 0m,
            UnitCost = balance?.AverageUnitCost ?? 0m,
            RowVersion = balance?.RowVersion ?? 0
        };
    }
}
