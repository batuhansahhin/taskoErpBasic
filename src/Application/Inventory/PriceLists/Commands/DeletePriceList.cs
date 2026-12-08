using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Inventory.PriceLists.Commands;

[Authorize(Roles = "Administrator,StockClerk,Finance")]
public record DeletePriceListCommand(int Id) : IRequest;

public class DeletePriceListCommandHandler : IRequestHandler<DeletePriceListCommand>
{
    private readonly IApplicationDbContext _context;

    public DeletePriceListCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task Handle(DeletePriceListCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);

        var entity = await _context.PriceLists
            .SingleOrDefaultAsync(p => p.Id == request.Id && p.CompanyId == companyId, cancellationToken);

        Guard.Against.NotFound(request.Id, entity);

        _context.PriceLists.Remove(entity);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
