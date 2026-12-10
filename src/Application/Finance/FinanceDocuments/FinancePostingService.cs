using Tasko.Application.Parties;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;

namespace Tasko.Application.Finance.FinanceDocuments;

/// <summary>
/// Finans fişini işler: tip kuralı ve denklik domain'de doğrulanır, cari satırları müşteri/tedarikçi defterine fişe bağlı yazılır.
/// Kasa ve banka bakiyesi işlenmiş fiş satırlarından okunur; ayrı defter yazılmaz. Tahsilat, ödeme ve açılış komutları da bu yolu kullanır.
/// </summary>
public interface IFinancePostingService
{
    /// <param name="paymentMethod">Cari defterine yazılacak ödeme şekli; boşsa başlık kartından (kasa → nakit, banka → havale) gelir.</param>
    void Post(FinanceDocument document, PaymentMethod? paymentMethod = null);
}

public sealed class FinancePostingService : IFinancePostingService
{
    private readonly IPartyLedgerService _ledger;
    private readonly TimeProvider _timeProvider;

    public FinancePostingService(IPartyLedgerService ledger, TimeProvider timeProvider)
    {
        _ledger = ledger;
        _timeProvider = timeProvider;
    }

    public void Post(FinanceDocument document, PaymentMethod? paymentMethod = null)
    {
        document.Post(_timeProvider.GetUtcNow());

        var method = paymentMethod ?? document.Lines.FirstOrDefault(line => line.IsHeader)?.AccountKind switch
        {
            FinanceAccountKind.Cash => PaymentMethod.Cash,
            FinanceAccountKind.Bank => PaymentMethod.Transfer,
            _ => (PaymentMethod?)null
        };
        var opening = document.DocumentType == FinanceDocumentType.Opening;

        foreach (var line in document.Lines)
        {
            var reference = new PartyLedgerReference(
                document.DocumentNo, PaymentMethod: method, Note: line.Note ?? document.Description);

            if (line.CustomerId is int customerId)
            {
                // Müşteri: borç bakiyeyi artırır (+), alacak azaltır (−).
                var (type, amount) = opening
                    ? (CustomerLedgerEntryType.OpeningBalance, line.Debit - line.Credit)
                    : line.Credit > 0
                        ? (CustomerLedgerEntryType.Collection, line.Credit)
                        : (CustomerLedgerEntryType.FinanceDocument, line.Debit);
                // Navigasyonla bağlanır: aynı SaveChanges içinde oluşturulan fişin Id'si henüz yoktur.
                _ledger.RecordCustomer(document.CompanyId, customerId, type, document.DocumentDate, amount, reference).FinanceDocument = document;
            }
            else if (line.SupplierId is int supplierId)
            {
                // Tedarikçi: alacak bizim borcumuzu artırır (+), borç azaltır (−).
                var (type, amount) = opening
                    ? (SupplierLedgerEntryType.OpeningBalance, line.Credit - line.Debit)
                    : line.Debit > 0
                        ? (SupplierLedgerEntryType.Payment, line.Debit)
                        : (SupplierLedgerEntryType.FinanceDocument, line.Credit);
                _ledger.RecordSupplier(document.CompanyId, supplierId, type, document.DocumentDate, amount, reference).FinanceDocument = document;
            }
        }
    }
}
