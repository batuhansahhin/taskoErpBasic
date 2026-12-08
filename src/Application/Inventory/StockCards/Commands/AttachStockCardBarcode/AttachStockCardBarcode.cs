using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Entities;

namespace Tasko.Application.Inventory.StockCards.Commands.AttachStockCardBarcode;

[Authorize(Roles = RoleSets.InventoryWrite)]
public record AttachStockCardBarcodeCommand(int StockCardId, string Barcode) : IRequest;

public class AttachStockCardBarcodeCommandValidator : AbstractValidator<AttachStockCardBarcodeCommand>
{
    private readonly IApplicationDbContext _context;

    public AttachStockCardBarcodeCommandValidator(IApplicationDbContext context)
    {
        _context = context;

        RuleFor(command => command.Barcode)
            .NotEmpty()
            .MaximumLength(32)
            .MustAsync(BeFree).WithMessage("Barkod başka bir kartta kayıtlı.");
    }

    private async Task<bool> BeFree(string barcode, CancellationToken cancellationToken)
    {
        var code = barcode.Trim();
        var onCard = await _context.StockCards.AnyAsync(card => card.Barcode == code, cancellationToken);
        var onExtra = await _context.StockCardBarcodes.AnyAsync(item => item.Barcode == code, cancellationToken);
        return !onCard && !onExtra;
    }
}

public class AttachStockCardBarcodeCommandHandler : IRequestHandler<AttachStockCardBarcodeCommand>
{
    private readonly IApplicationDbContext _context;

    public AttachStockCardBarcodeCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task Handle(AttachStockCardBarcodeCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var card = await _context.StockCards.FirstOrDefaultAsync(
            item => item.Id == request.StockCardId && item.CompanyId == companyId,
            cancellationToken);
        Guard.Against.NotFound(request.StockCardId, card);

        _context.StockCardBarcodes.Add(new StockCardBarcode
        {
            CompanyId = card.CompanyId,
            StockCardId = card.Id,
            Barcode = request.Barcode.Trim()
        });
        await _context.SaveChangesAsync(cancellationToken);
    }
}
