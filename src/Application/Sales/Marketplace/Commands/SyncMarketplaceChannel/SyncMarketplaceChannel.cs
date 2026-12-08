using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
namespace Tasko.Application.Sales.Marketplace.Commands.SyncMarketplaceChannel;

[Authorize(Roles = RoleSets.Channels)]
public record SyncMarketplaceChannelCommand(int CredentialId) : IRequest<MarketplaceSyncResult>;

public class SyncMarketplaceChannelCommandHandler : IRequestHandler<SyncMarketplaceChannelCommand, MarketplaceSyncResult>
{
    private readonly IMarketplaceSyncService _sync;

    public SyncMarketplaceChannelCommandHandler(IMarketplaceSyncService sync)
    {
        _sync = sync;
    }

    public Task<MarketplaceSyncResult> Handle(SyncMarketplaceChannelCommand request, CancellationToken cancellationToken)
    {
        return _sync.SyncCredentialAsync(request.CredentialId, cancellationToken);
    }
}
