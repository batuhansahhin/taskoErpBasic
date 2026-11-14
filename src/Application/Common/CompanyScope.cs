using ErpLite.Application.Common.Interfaces;

namespace ErpLite.Application.Common;

public static class CompanyScope
{
    public static async Task<int> RequireIdAsync(IApplicationDbContext context, CancellationToken cancellationToken)
    {
        var company = await context.Companies
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);

        var found = Guard.Against.NotFound("default", company);

        return found.Id;
    }
}
