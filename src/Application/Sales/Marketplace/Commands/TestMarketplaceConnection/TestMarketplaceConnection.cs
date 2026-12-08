using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
namespace Tasko.Application.Sales.Marketplace.Commands.TestMarketplaceConnection;

[Authorize(Roles = RoleSets.Channels)]
public record TestMarketplaceConnectionCommand(int CredentialId) : IRequest<MarketplaceConnectionResult>;

public class TestMarketplaceConnectionCommandHandler : IRequestHandler<TestMarketplaceConnectionCommand, MarketplaceConnectionResult>
{
    private readonly IMarketplaceSyncService _sync;

    public TestMarketplaceConnectionCommandHandler(IMarketplaceSyncService sync)
    {
        _sync = sync;
    }

    public Task<MarketplaceConnectionResult> Handle(TestMarketplaceConnectionCommand request, CancellationToken cancellationToken)
    {
        return _sync.TestAsync(request.CredentialId, cancellationToken);
    }
}
