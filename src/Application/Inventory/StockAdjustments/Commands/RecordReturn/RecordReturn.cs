using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;
using Tasko.Domain.Inventory;

namespace Tasko.Application.Inventory.StockAdjustments.Commands.RecordReturn;

[Authorize(Roles = RoleSets.StockMovements)]
public record RecordReturnCommand : IRequest<StockMovementResultDto>
{
    public int WarehouseId { get; init; }

    public int? StockCardId { get; init; }

    public string? Barcode { get; init; }

    public decimal Quantity { get; init; }

    public bool IsDamaged { get; init; }

    public int? CustomerId { get; init; }

    public decimal UnitPrice { get; init; }
}

public class RecordReturnCommandValidator : AbstractValidator<RecordReturnCommand>
{
    public RecordReturnCommandValidator()
    {
        RuleFor(command => command.WarehouseId).GreaterThan(0).WithMessage("Depo seçin.");
        RuleFor(command => command.Quantity).GreaterThan(0).WithMessage("Miktar sıfırdan büyük olmalı.");
        RuleFor(command => command.UnitPrice).GreaterThanOrEqualTo(0).WithMessage("Satış fiyatı negatif olamaz.");
    }
}

public class RecordReturnCommandHandler : IRequestHandler<RecordReturnCommand, StockMovementResultDto>
{
    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _timeProvider;

    public RecordReturnCommandHandler(IApplicationDbContext context, TimeProvider timeProvider)
    {
        _context = context;
        _timeProvider = timeProvider;
    }

    public async Task<StockMovementResultDto> Handle(RecordReturnCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        await StockAdjustment.RequireWarehouseAsync(_context, companyId, request.WarehouseId, cancellationToken);
        var card = await StockAdjustment.ResolveCardAsync(_context, companyId, request.StockCardId, request.Barcode, cancellationToken);
        var unitPrice = request.UnitPrice > 0
            ? request.UnitPrice
            : await StockAdjustment.StorePriceAsync(_context, companyId, card.Id, cancellationToken);
        var customer = await StockAdjustment.CreditCustomerAsync(_context, companyId, request.CustomerId, unitPrice, cancellationToken);

        if (request.IsDamaged)
        {
            return await StockAdjustment.SaveDraftAsync(
                _context,
                _timeProvider,
                companyId,
                request.WarehouseId,
                card,
                request.Quantity,
                StockDocumentType.WasteOut,
                0,
                "Hasarlı iade",
                unitPrice,
                customer,
                cancellationToken);
        }

        return await StockAdjustment.SaveDraftAsync(
            _context,
            _timeProvider,
            companyId,
            request.WarehouseId,
            card,
            request.Quantity,
            StockDocumentType.ReturnIn,
            null,
            "İade girişi",
            unitPrice,
            customer,
            cancellationToken);
    }
}
