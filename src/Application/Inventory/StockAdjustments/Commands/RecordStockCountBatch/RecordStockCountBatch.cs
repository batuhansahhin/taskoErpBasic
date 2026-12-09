using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Inventory.StockAdjustments;
using Tasko.Application.Inventory.StockEntries;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Inventory.StockAdjustments.Commands.RecordStockCountBatch;

public record StockCountLineInput
{
    public int? StockCardId { get; init; }

    public string? Barcode { get; init; }

    public decimal CountedQuantity { get; init; }
}

[Authorize(Roles = RoleSets.StockMovements)]
public record RecordStockCountBatchCommand : IRequest<IReadOnlyList<StockMovementResultDto>>
{
    public int WarehouseId { get; init; }

    public List<StockCountLineInput> Lines { get; init; } = [];
}

public class RecordStockCountBatchCommandValidator : AbstractValidator<RecordStockCountBatchCommand>
{
    public RecordStockCountBatchCommandValidator()
    {
        RuleFor(command => command.WarehouseId).GreaterThan(0);
        RuleFor(command => command.Lines).NotEmpty();
        RuleForEach(command => command.Lines).ChildRules(line =>
        {
            line.RuleFor(item => item.CountedQuantity).GreaterThanOrEqualTo(0);
        });
    }
}

public class RecordStockCountBatchCommandHandler : IRequestHandler<RecordStockCountBatchCommand, IReadOnlyList<StockMovementResultDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _timeProvider;

    public RecordStockCountBatchCommandHandler(IApplicationDbContext context, TimeProvider timeProvider)
    {
        _context = context;
        _timeProvider = timeProvider;
    }

    public async Task<IReadOnlyList<StockMovementResultDto>> Handle(RecordStockCountBatchCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        await StockAdjustment.RequireWarehouseAsync(_context, companyId, request.WarehouseId, cancellationToken);

        var today = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);
        StockDocument? document = null;
        decimal firstAvailable = 0m;
        decimal firstUnitCost = 0m;
        long firstRowVersion = 0;

        foreach (var line in request.Lines)
        {
            var card = await StockAdjustment.ResolveCardAsync(_context, companyId, line.StockCardId, line.Barcode, cancellationToken);
            var current = await StockAdjustment.CurrentAsync(_context, companyId, request.WarehouseId, card.Id, cancellationToken);
            var diff = line.CountedQuantity - current.AvailableQuantity;
            if (diff == 0)
            {
                continue;
            }

            var sign = diff > 0 ? 1 : -1;
            var balance = await _context.StockBalances
                .AsNoTracking()
                .SingleOrDefaultAsync(item => item.CompanyId == companyId
                    && item.WarehouseId == request.WarehouseId
                    && item.StockCardId == card.Id, cancellationToken);
            var average = balance?.AverageUnitCost ?? 0m;
            var unitCost = sign > 0 ? StockAdjustment.CountSurplusUnitCost(average, card) : average;

            if (document is null)
            {
                var documentNo = await DocumentNumbers.NextAsync(_context, companyId, StockDocumentType.CountDiff, cancellationToken);
                document = StockDocument.CreateDraft(
                    companyId,
                    StockDocumentType.CountDiff,
                    documentNo,
                    today,
                    request.WarehouseId,
                    "Sayım farkı");
                _context.StockDocuments.Add(document);
                firstAvailable = current.AvailableQuantity;
                firstUnitCost = unitCost;
                firstRowVersion = current.RowVersion;
            }

            document.AddLine(card.Id, Math.Abs(diff), unitCost, movementSign: sign);
        }

        if (document is null)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Lines), "Sayım farkı yok.")]);
        }

        await _context.SaveChangesAsync(cancellationToken);

        return
        [
            new StockMovementResultDto
            {
                DocumentId = document.Id,
                DocumentNo = document.DocumentNo,
                DocumentType = StockDocumentType.CountDiff,
                AvailableQuantity = firstAvailable,
                UnitCost = firstUnitCost,
                RowVersion = firstRowVersion
            }
        ];
    }
}
