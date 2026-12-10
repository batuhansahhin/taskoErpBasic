using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Exceptions;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Finance.FinanceDocuments;

/// <summary>Satırların kartlarını firma içinde doğrular, fişe ekler ve tip kuralını (denklik dahil) taslakta da uygular.</summary>
internal static class FinanceDocumentBuilder
{
    public static async Task FillAsync(
        IApplicationDbContext context, int companyId, FinanceDocument document, IReadOnlyList<FinanceDocumentLineInput> lines, CancellationToken cancellationToken)
    {
        await EnsureAccountsAsync(context, companyId, lines, cancellationToken);
        var expenseIds = lines.Where(line => line.AccountKind == FinanceAccountKind.Expense).Select(line => line.AccountId).Distinct().ToList();
        var expenseVat = expenseIds.Count == 0
            ? new Dictionary<int, decimal>()
            : await context.ExpenseCards.Where(card => expenseIds.Contains(card.Id))
                .ToDictionaryAsync(card => card.Id, card => card.PurchaseVatRate, cancellationToken);
        try
        {
            document.ClearLines();
            foreach (var line in lines)
            {
                var vatRate = line.AccountKind == FinanceAccountKind.Expense
                    ? line.VatRate ?? expenseVat.GetValueOrDefault(line.AccountId)
                    : line.VatRate;
                document.AddLine(line.AccountKind, line.AccountId, line.Side, line.Amount, line.IsHeader, line.Note, vatRate);
            }

            document.Validate();
        }
        catch (DocumentPostingException ex)
        {
            throw new ValidationException([new ValidationFailure("Lines", ex.Message)]);
        }
    }

    private static async Task EnsureAccountsAsync(
        IApplicationDbContext context, int companyId, IReadOnlyList<FinanceDocumentLineInput> lines, CancellationToken cancellationToken)
    {
        var failures = new List<ValidationFailure>();

        async Task CheckAsync(FinanceAccountKind kind, Func<IReadOnlyList<int>, Task<List<int>>> activeIds, string missing)
        {
            var ids = lines.Where(line => line.AccountKind == kind).Select(line => line.AccountId).Distinct().ToList();
            if (ids.Count == 0)
            {
                return;
            }

            var found = await activeIds(ids);
            failures.AddRange(ids.Except(found).Select(id => new ValidationFailure("Lines", $"{missing} (#{id}).")));
        }

        // Pasif cari kartın açık bakiyesi tahsil edilebilir / ödenebilir; kasa, banka ve masraf kartı aktif olmalı.
        await CheckAsync(FinanceAccountKind.Customer, ids => context.Customers
            .Where(card => card.CompanyId == companyId && ids.Contains(card.Id)).Select(card => card.Id).ToListAsync(cancellationToken),
            "Müşteri bulunamadı");
        await CheckAsync(FinanceAccountKind.Supplier, ids => context.Suppliers
            .Where(card => card.CompanyId == companyId && ids.Contains(card.Id)).Select(card => card.Id).ToListAsync(cancellationToken),
            "Tedarikçi bulunamadı");
        await CheckAsync(FinanceAccountKind.Cash, ids => context.CashAccounts
            .Where(card => card.CompanyId == companyId && card.IsActive && ids.Contains(card.Id)).Select(card => card.Id).ToListAsync(cancellationToken),
            "Kasa bulunamadı veya pasif");
        await CheckAsync(FinanceAccountKind.Bank, ids => context.BankAccounts
            .Where(card => card.CompanyId == companyId && card.IsActive && ids.Contains(card.Id)).Select(card => card.Id).ToListAsync(cancellationToken),
            "Banka hesabı bulunamadı veya pasif");
        await CheckAsync(FinanceAccountKind.Expense, ids => context.ExpenseCards
            .Where(card => card.CompanyId == companyId && card.IsActive && ids.Contains(card.Id)).Select(card => card.Id).ToListAsync(cancellationToken),
            "Masraf kartı bulunamadı veya pasif");

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }
    }
}
