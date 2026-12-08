using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;
using Tasko.Domain.Inventory;

namespace Tasko.Application.Inventory.StockAdjustments.Commands.RecordWaste;

[Authorize(Roles = RoleSets.StockMovements)]
public record RecordWasteCommand : IRequest<StockMovementResultDto>
{
    public int WarehouseId { get; init; }

    public int? StockCardId { get; init; }

    public string? Barcode { get; init; }

    public decimal Quantity { get; init; }
}

public class RecordWasteCommandValidator : AbstractValidator<RecordWasteCommand>
{
    public RecordWasteCommandValidator()
    {
        RuleFor(command => command.WarehouseId).GreaterThan(0).WithMessage("Depo seçin.");
        RuleFor(command => command.Quantity).GreaterThan(0).WithMessage("Miktar sıfırdan büyük olmalı.");
    }
}

public class RecordWasteCommandHandler : IRequestHandler<RecordWasteCommand, StockMovementResultDto>
{
    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _timeProvider;

    public RecordWasteCommandHandler(IApplicationDbContext context, TimeProvider timeProvider)
    {
        _context = context;
        _timeProvider = timeProvider;
    }

    public async Task<StockMovementResultDto> Handle(RecordWasteCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        await StockAdjustment.RequireWarehouseAsync(_context, companyId, request.WarehouseId, cancellationToken);
        var card = await StockAdjustment.ResolveCardAsync(_context, companyId, request.StockCardId, request.Barcode, cancellationToken);

        return await StockAdjustment.SaveDraftAsync(
            _context,
            _timeProvider,
            companyId,
            request.WarehouseId,
            card,
            request.Quantity,
            StockDocumentType.WasteOut,
            null,
            "Fire çıkışı",
            0m,
            null,
            cancellationToken);
    }
}
