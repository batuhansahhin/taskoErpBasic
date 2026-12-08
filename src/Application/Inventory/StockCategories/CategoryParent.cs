using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;

namespace Tasko.Application.Inventory.StockCategories;

internal static class CategoryParent
{
    public static async Task<bool> IsValid(
        IApplicationDbContext context,
        int? parentId,
        int? selfId,
        CancellationToken cancellationToken)
    {
        if (parentId is not > 0)
        {
            return true;
        }

        if (selfId is > 0 && parentId == selfId)
        {
            return false;
        }

        var companyId = await CompanyScope.RequireIdAsync(context, cancellationToken);
        var rows = await context.StockCategories
            .AsNoTracking()
            .Where(category => category.CompanyId == companyId)
            .Select(category => new { category.Id, category.ParentId })
            .ToListAsync(cancellationToken);
        if (rows.All(row => row.Id != parentId))
        {
            return false;
        }

        var cursor = parentId;
        for (var guard = 0; cursor is > 0 && guard < 32; guard++)
        {
            if (selfId is > 0 && cursor == selfId)
            {
                return false;
            }

            cursor = rows.SingleOrDefault(row => row.Id == cursor)?.ParentId;
        }

        return cursor is not > 0;
    }
}
