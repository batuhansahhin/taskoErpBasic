using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Enums;

namespace Tasko.Application.Finance.FinanceDocuments;

/// <summary>
/// Kasa ve banka bakiyesi ile hareket kilidi finans fişi satırlarından okunur. Bakiye = işlenmiş satırların borç − alacak toplamı.
/// Kilit: herhangi bir fişte (taslak dahil) kullanılan kart; silinirse fiş satırı yetim kalacağından taslak da kilitler.
/// </summary>
public static class FinanceAccountBalances
{
    public static async Task<Dictionary<int, decimal>> CashAsync(IApplicationDbContext context, int companyId, CancellationToken cancellationToken) =>
        await context.FinanceDocumentLines.AsNoTracking()
            .Where(l => l.CashAccountId != null && l.FinanceDocument.CompanyId == companyId && l.FinanceDocument.Status == DocumentStatus.Posted)
            .GroupBy(l => l.CashAccountId!.Value)
            .Select(g => new { Id = g.Key, Balance = g.Sum(l => l.Debit - l.Credit) })
            .ToDictionaryAsync(x => x.Id, x => x.Balance, cancellationToken);

    public static async Task<Dictionary<int, decimal>> BankAsync(IApplicationDbContext context, int companyId, CancellationToken cancellationToken) =>
        await context.FinanceDocumentLines.AsNoTracking()
            .Where(l => l.BankAccountId != null && l.FinanceDocument.CompanyId == companyId && l.FinanceDocument.Status == DocumentStatus.Posted)
            .GroupBy(l => l.BankAccountId!.Value)
            .Select(g => new { Id = g.Key, Balance = g.Sum(l => l.Debit - l.Credit) })
            .ToDictionaryAsync(x => x.Id, x => x.Balance, cancellationToken);

    public static async Task<List<int>> UsedCashIdsAsync(IApplicationDbContext context, int companyId, CancellationToken cancellationToken) =>
        await context.FinanceDocumentLines.AsNoTracking()
            .Where(l => l.CashAccountId != null && l.FinanceDocument.CompanyId == companyId)
            .Select(l => l.CashAccountId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);

    public static async Task<List<int>> UsedExpenseIdsAsync(IApplicationDbContext context, int companyId, CancellationToken cancellationToken) =>
        await context.FinanceDocumentLines.AsNoTracking()
            .Where(l => l.ExpenseCardId != null && l.FinanceDocument.CompanyId == companyId)
            .Select(l => l.ExpenseCardId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);

    public static async Task<List<int>> UsedBankIdsAsync(IApplicationDbContext context, int companyId, CancellationToken cancellationToken) =>
        await context.FinanceDocumentLines.AsNoTracking()
            .Where(l => l.BankAccountId != null && l.FinanceDocument.CompanyId == companyId)
            .Select(l => l.BankAccountId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);
}
