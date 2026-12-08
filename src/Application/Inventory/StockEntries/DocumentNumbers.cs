using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Inventory;

namespace Tasko.Application.Inventory.StockEntries;

internal static class DocumentNumbers
{
    public static async Task<string> NextAsync(
        IApplicationDbContext context,
        int companyId,
        StockDocumentType documentType,
        CancellationToken cancellationToken)
    {
        var key = documentType.ToString();
        var sequence = await context.NumberSequences
            .SingleOrDefaultAsync(s => s.CompanyId == companyId && s.DocumentType == key, cancellationToken);

        if (sequence is null)
        {
            sequence = new NumberSequence
            {
                CompanyId = companyId,
                DocumentType = key,
                LastNumber = 0
            };
            context.NumberSequences.Add(sequence);
        }

        sequence.LastNumber++;

        var prefix = DocumentPostingRules.NumberPrefix(documentType);
        return string.IsNullOrEmpty(prefix)
            ? sequence.LastNumber.ToString("000000")
            : $"{prefix}-{sequence.LastNumber:000000}";
    }
}
