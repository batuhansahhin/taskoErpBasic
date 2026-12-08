using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Inventory.StockCategories.Commands.DeleteStockCategory;

[Authorize(Roles = RoleSets.InventoryWrite)]
public record DeleteStockCategoryCommand(int Id) : IRequest;

public class DeleteStockCategoryCommandHandler : IRequestHandler<DeleteStockCategoryCommand>
{
    private readonly IApplicationDbContext _context;

    public DeleteStockCategoryCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task Handle(DeleteStockCategoryCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var category = await _context.StockCategories.SingleOrDefaultAsync(
            item => item.Id == request.Id && item.CompanyId == companyId,
            cancellationToken);
        Guard.Against.NotFound(request.Id, category);

        if (await _context.StockCategories.AnyAsync(item => item.ParentId == category.Id, cancellationToken))
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Id), "Alt grubu olan kategori silinemez.")]);
        }

        if (await _context.StockCards.AnyAsync(item => item.CategoryId == category.Id, cancellationToken))
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Id), "Ürün kartı bağlı kategori silinemez.")]);
        }

        _context.StockCategories.Remove(category);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
