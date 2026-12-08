using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Sales.Marketplace.Commands.DeleteMarketplaceCredential;

[Authorize(Roles = RoleSets.Channels)]
public record DeleteMarketplaceCredentialCommand(int Id) : IRequest;

public class DeleteMarketplaceCredentialCommandHandler : IRequestHandler<DeleteMarketplaceCredentialCommand>
{
    private readonly IApplicationDbContext _context;

    public DeleteMarketplaceCredentialCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task Handle(DeleteMarketplaceCredentialCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var credential = await _context.MarketplaceCredentials
            .SingleOrDefaultAsync(item => item.CompanyId == companyId && item.Id == request.Id, cancellationToken);
        Guard.Against.NotFound(request.Id, credential);
        _context.MarketplaceCredentials.Remove(credential);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
