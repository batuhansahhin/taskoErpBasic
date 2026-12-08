using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Exceptions;

namespace Tasko.Application.Inventory;

internal static class CountLock
{
    public static async Task EnsureAsync(IApplicationDbContext context, StockDocument document, CancellationToken cancellationToken)
    {
        var warehouseIds = new List<int> { document.WarehouseId };
        if (document.TargetWarehouseId is int targetId)
        {
            warehouseIds.Add(targetId);
        }

        var blocked = await context.StockDocuments.AnyAsync(item =>
            item.CompanyId == document.CompanyId
            && warehouseIds.Contains(item.WarehouseId)
            && item.Id != document.Id
            && item.DocumentType == StockDocumentType.CountDiff
            && item.Status == DocumentStatus.Posted
            && item.DocumentDate >= document.DocumentDate, cancellationToken);
        if (blocked)
        {
            throw new DocumentPostingException("Sayım fişi işlendiği için bu tarihe ve öncesine hareket yazılamaz.");
        }
    }
}
