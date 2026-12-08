using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;
using Tasko.Domain.Inventory;

namespace Tasko.Application.Inventory.StockAdjustments.Commands.RecordStockCount;

[Authorize(Roles = RoleSets.StockMovements)]
public record RecordStockCountCommand : IRequest<StockMovementResultDto>
{
    public int WarehouseId { get; init; }

    public int? StockCardId { get; init; }

    public string? Barcode { get; init; }

    public decimal CountedQuantity { get; init; }
}

public class RecordStockCountCommandValidator : AbstractValidator<RecordStockCountCommand>
{
    public RecordStockCountCommandValidator()
    {
        RuleFor(command => command.WarehouseId).GreaterThan(0).WithMessage("Depo seçin.");
        RuleFor(command => command.CountedQuantity).GreaterThanOrEqualTo(0).WithMessage("Sayılan adet negatif olamaz.");
    }
}

public class RecordStockCountCommandHandler : IRequestHandler<RecordStockCountCommand, StockMovementResultDto>
{
    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _timeProvider;

    public RecordStockCountCommandHandler(IApplicationDbContext context, TimeProvider timeProvider)
    {
        _context = context;
        _timeProvider = timeProvider;
    }

    public async Task<StockMovementResultDto> Handle(RecordStockCountCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        await StockAdjustment.RequireWarehouseAsync(_context, companyId, request.WarehouseId, cancellationToken);
        var card = await StockAdjustment.ResolveCardAsync(_context, companyId, request.StockCardId, request.Barcode, cancellationToken);
        var current = await StockAdjustment.CurrentAsync(_context, companyId, request.WarehouseId, card.Id, cancellationToken);
        var difference = request.CountedQuantity - current.AvailableQuantity;
        if (difference == 0)
        {
            return current;
        }

        return await StockAdjustment.SaveDraftAsync(
            _context,
            _timeProvider,
            companyId,
            request.WarehouseId,
            card,
            Math.Abs(difference),
            StockDocumentType.CountDiff,
            difference > 0 ? 1 : -1,
            "Sayım farkı",
            0m,
            null,
            cancellationToken);
    }
}
