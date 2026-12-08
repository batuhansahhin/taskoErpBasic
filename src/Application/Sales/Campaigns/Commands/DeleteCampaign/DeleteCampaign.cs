using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Sales.Campaigns.Commands.DeleteCampaign;

[Authorize(Roles = RoleSets.Channels)]
public record DeleteCampaignCommand(int Id) : IRequest;

public class DeleteCampaignCommandHandler : IRequestHandler<DeleteCampaignCommand>
{
    private readonly IApplicationDbContext _context;

    public DeleteCampaignCommandHandler(IApplicationDbContext context) => _context = context;

    public async Task Handle(DeleteCampaignCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var campaign = await _context.Campaigns
            .SingleOrDefaultAsync(item => item.Id == request.Id && item.CompanyId == companyId, cancellationToken);
        campaign = Guard.Against.NotFound(request.Id, campaign);
        _context.Campaigns.Remove(campaign);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
