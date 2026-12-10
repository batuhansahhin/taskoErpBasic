using Tasko.Application.Common.Interfaces;
using Tasko.Application.Numbering;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Exceptions;
using Tasko.Domain.Finance;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Finance.FinanceDocuments;

/// <summary>
/// Cari kartındaki tahsilat, ödeme ve açılış işlemleri için tek adımda fiş oluşturup işler. Cari deftere doğrudan yazılmaz;
/// satırlar fiş motorundan geçer. Değişiklikleri çağıran kaydeder.
/// </summary>
internal static class QuickFinanceDocument
{
    public static async Task<FinanceDocument> CreateAndPostAsync(
        IApplicationDbContext context,
        IFinancePostingService posting,
        int companyId,
        FinanceDocumentType type,
        DateOnly date,
        string? description,
        IReadOnlyList<FinanceDocumentLineInput> lines,
        PaymentMethod? paymentMethod,
        CancellationToken cancellationToken)
    {
        var number = await NumberSeriesBook.NextAsync(context, companyId, FinancePostingRules.NumberSeriesKey(type), cancellationToken);
        var document = FinanceDocument.CreateDraft(companyId, type, number, date, description);
        await FinanceDocumentBuilder.FillAsync(context, companyId, document, lines, cancellationToken);
        context.FinanceDocuments.Add(document);
        try
        {
            posting.Post(document, paymentMethod);
        }
        catch (DocumentPostingException ex)
        {
            throw new ValidationException([new ValidationFailure("Lines", ex.Message)]);
        }

        return document;
    }

    /// <summary>Kasa veya banka hesabından tam olarak biri: başlık satırı.</summary>
    public static FinanceDocumentLineInput Header(int? cashAccountId, int? bankAccountId, FinanceSide side, decimal amount) => new()
    {
        AccountKind = cashAccountId is not null ? FinanceAccountKind.Cash : FinanceAccountKind.Bank,
        AccountId = cashAccountId ?? bankAccountId ?? 0,
        Side = side,
        Amount = amount,
        IsHeader = true
    };
}
