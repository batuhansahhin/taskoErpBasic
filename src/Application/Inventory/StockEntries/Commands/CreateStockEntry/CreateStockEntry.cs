using Tasko.Application.Parties;
using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Inventory.StockEntries;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Inventory;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;

[Authorize(Roles = RoleSets.StockMovements)]
public record CreateStockEntryCommand : IRequest<int>
{
    public StockDocumentType DocumentType { get; init; }

    public DateOnly DocumentDate { get; init; }

    public int WarehouseId { get; init; }

    public int? TargetWarehouseId { get; init; }

    public int? MovementSign { get; init; }

    public string? Description { get; init; }

    public int? SupplierId { get; init; }

    public int? CustomerId { get; init; }

    public List<StockEntryLineInput> Lines { get; init; } = [];
}

public class CreateStockEntryCommandHandler : IRequestHandler<CreateStockEntryCommand, int>
{
    private readonly IApplicationDbContext _context;

    public CreateStockEntryCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(CreateStockEntryCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var documentNo = await DocumentNumbers.NextAsync(_context, companyId, request.DocumentType, cancellationToken);

        if (request.SupplierId is > 0)
        {
            var supplierExists = await _context.Suppliers.AnyAsync(
                item => item.Id == request.SupplierId && item.CompanyId == companyId,
                cancellationToken);
            if (!supplierExists)
            {
                throw new ValidationException([new ValidationFailure(nameof(request.SupplierId), "Tedarikçi bulunamadı.")]);
            }
        }

        if (request.DocumentType == StockDocumentType.Transfer)
        {
            if (request.TargetWarehouseId is not int targetId || targetId <= 0 || targetId == request.WarehouseId)
            {
                throw new ValidationException([new ValidationFailure(nameof(request.TargetWarehouseId), "Hedef depo kaynak depodan farklı olmalı.")]);
            }

            var targetExists = await _context.Warehouses.AnyAsync(
                item => item.Id == targetId && item.CompanyId == companyId,
                cancellationToken);
            if (!targetExists)
            {
                throw new ValidationException([new ValidationFailure(nameof(request.TargetWarehouseId), "Hedef depo bulunamadı.")]);
            }
        }

        var lineCardIds = request.Lines.Select(line => line.StockCardId).Distinct().ToList();
        var hasService = await _context.StockCards.AnyAsync(
            card => card.CompanyId == companyId && lineCardIds.Contains(card.Id) && card.CardType == StockCardType.Service,
            cancellationToken);
        if (hasService)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Lines), StockCardKinds.ServiceNotAllowedMessage)]);
        }

        var document = StockDocument.CreateDraft(
            companyId,
            request.DocumentType,
            documentNo,
            request.DocumentDate,
            request.WarehouseId,
            request.Description);
        document.SupplierId = request.SupplierId is > 0 ? request.SupplierId : null;
        document.CustomerId = request.CustomerId is > 0 ? request.CustomerId : null;
        document.PartyAddressText = await PartyDocumentAddress.ResolveAsync(
            _context, companyId, document.CustomerId, document.SupplierId, cancellationToken);
        document.TargetWarehouseId = request.DocumentType == StockDocumentType.Transfer ? request.TargetWarehouseId : null;
        document.MovementSign = request.MovementSign;

        // Manuel girişte birim maliyet girilmezse kartın alış fiyatı, o da 0 ise son alış maliyeti kullanılır.
        var purchasePrices = request.DocumentType == StockDocumentType.ManualEntry
            ? await PurchasePricesAsync(companyId, request.Lines, cancellationToken)
            : new Dictionary<int, decimal>();
        foreach (var line in request.Lines)
        {
            var unitCost = line.UnitCost > 0 ? line.UnitCost : purchasePrices.GetValueOrDefault(line.StockCardId);
            document.AddLine(line.StockCardId, line.Quantity, unitCost, note: line.Note);
        }

        _context.StockDocuments.Add(document);
        await _context.SaveChangesAsync(cancellationToken);

        return document.Id;
    }

    private async Task<Dictionary<int, decimal>> PurchasePricesAsync(
        int companyId,
        IReadOnlyList<StockEntryLineInput> lines,
        CancellationToken cancellationToken)
    {
        var ids = lines.Where(line => line.UnitCost <= 0).Select(line => line.StockCardId).Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        var prices = await _context.StockCards.AsNoTracking()
            .Where(card => card.CompanyId == companyId && ids.Contains(card.Id))
            .ToDictionaryAsync(card => card.Id, card => card.PurchasePrice, cancellationToken);

        var missing = prices.Where(item => item.Value <= 0).Select(item => item.Key).ToList();
        if (missing.Count > 0)
        {
            var lastCosts = await _context.StockDocumentLines.AsNoTracking()
                .Where(line => missing.Contains(line.StockCardId)
                    && line.UnitCost > 0
                    && line.StockDocument.CompanyId == companyId
                    && line.StockDocument.Status == DocumentStatus.Posted
                    && line.StockDocument.DocumentType == StockDocumentType.ManualEntry)
                .OrderByDescending(line => line.StockDocument.DocumentDate)
                .ThenByDescending(line => line.Id)
                .Select(line => new { line.StockCardId, line.UnitCost })
                .ToListAsync(cancellationToken);
            foreach (var cost in lastCosts.DistinctBy(item => item.StockCardId))
            {
                prices[cost.StockCardId] = cost.UnitCost;
            }
        }

        return prices;
    }
}
