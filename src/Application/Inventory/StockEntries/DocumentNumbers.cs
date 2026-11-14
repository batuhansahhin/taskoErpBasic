using ErpLite.Application.Common.Interfaces;
using ErpLite.Domain.Entities;
using ErpLite.Domain.Enums;
using ErpLite.Domain.Inventory;

namespace ErpLite.Application.Inventory.StockEntries;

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

        return $"{DocumentPostingRules.NumberPrefix(documentType)}-{sequence.LastNumber:000000}";
    }
}
