using Tasko.Application.Common.Interfaces;
using Tasko.Application.Finance.FinanceDocuments;
using Tasko.Application.Parties;
using Tasko.Application.Parties.Customers;
using Tasko.Application.Sales.Marketplace.Commands.IngestMarketplaceOrder;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Finance;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.ChannelSales;

/// <summary>
/// Kanal satışını tek çekirdeğe işleyen ortak yol. Vitrin: Perakende Müşteri carisine satış borcu, ödeme alındıysa
/// tahsilat banka hesabına Gelen Havale. Pazaryeri (Sprint 8.1): kargolanınca o pazaryerinin carisine satış borcu;
/// tahsilat yazılmaz, para hakedişle gelir. Stok çıkışı siparişte yapılır (taslak/işlenmiş satış belgesi).
/// Değişiklikleri çağıran kaydeder ve transaction'ı çağıran açar.
/// </summary>
internal static class ChannelSalePosting
{
    public const string CardPayment = "Kredi Kartı";
    public const string TransferPayment = "Havale-EFT";
    public const string CashOnDelivery = "Kapıda Ödeme";

    public const string MissingBankMessage = "Vitrin tahsilat banka hesabı seçilmemiş. Vitrin Ayarları'ndan seçin.";

    /// <summary>Kart ve havale ödemesi tahsilatı bankaya yazılır; bu yüzden tahsilat bankası gerekir.</summary>
    public static bool CollectsToBank(string? paymentMethod) => paymentMethod is CardPayment or TransferPayment;

    /// <summary>Sipariş tutarı: satırlar − indirim + kargo.</summary>
    public static decimal Total(MarketplaceOrder order) => decimal.Round(
        order.Lines.Sum(line => line.Quantity * line.UnitPrice) - order.DiscountAmount + order.ShippingFee,
        2,
        MidpointRounding.AwayFromZero);

    /// <summary>Vitrinde ödemesi alınmamış (kart ödenmedi, havale onaylanmadı) sipariş paketlenemez ve sevk edilemez.</summary>
    public static bool IsPaymentCleared(MarketplaceOrder order)
    {
        if (order.Channel != SalesChannel.B2C)
        {
            return true;
        }

        return order.PaymentMethod switch
        {
            CardPayment => order.PaymentStatus == PaymentStatus.Paid,
            TransferPayment => order.TransferReceived,
            _ => true
        };
    }

    public static async Task<int> RequireCollectionBankAsync(IApplicationDbContext context, int companyId, CancellationToken cancellationToken)
    {
        var bankId = await context.Companies.AsNoTracking()
            .Where(company => company.Id == companyId)
            .Select(company => company.B2CCollectionBankAccountId)
            .SingleAsync(cancellationToken);
        if (bankId is int id && await context.BankAccounts.AnyAsync(bank => bank.Id == id && bank.CompanyId == companyId && bank.IsActive, cancellationToken))
        {
            return id;
        }

        throw new ValidationException([new ValidationFailure("PaymentMethod", MissingBankMessage)]);
    }

    /// <summary>
    /// Satışı cariye yazar; <paramref name="collect"/> ise tahsilatı da bankaya işler. Aynı sipariş ikinci kez işlenmez.
    /// </summary>
    public static async Task RecordAsync(
        IApplicationDbContext context,
        IPartyLedgerService ledger,
        IFinancePostingService? financePosting,
        MarketplaceOrder order,
        bool collect,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (order.SaleRecordedAt is not null)
        {
            return;
        }

        var total = Total(order);
        order.SaleRecordedAt = now;
        if (total <= 0)
        {
            return;
        }

        var bankId = collect ? await RequireCollectionBankAsync(context, order.CompanyId, cancellationToken) : 0;
        var customer = await SaleCustomerAsync(context, order, cancellationToken);
        var date = DateOnly.FromDateTime(now.LocalDateTime);
        var documentNo = await DocumentNoAsync(context, order, cancellationToken);
        ledger.RecordCustomer(order.CompanyId, customer.Id, CustomerLedgerEntryType.CreditSale, date, total,
            new PartyLedgerReference(documentNo, order.StockDocumentId, Note: $"{ChannelTitle(order.Channel)} siparişi {order.OrderNumber}"));

        if (!collect)
        {
            return;
        }

        var collection = await QuickFinanceDocument.CreateAndPostAsync(
            context,
            financePosting ?? throw new InvalidOperationException("Tahsilat için finans servisi gerekir."),
            order.CompanyId,
            FinanceDocumentType.IncomingTransfer,
            date,
            $"{order.OrderNumber} vitrin tahsilatı",
            [
                QuickFinanceDocument.Header(null, bankId, FinanceSide.Debit, total),
                new FinanceDocumentLineInput
                {
                    AccountKind = FinanceAccountKind.Customer,
                    AccountId = customer.Id,
                    Side = FinanceSide.Credit,
                    Amount = total,
                    Note = order.OrderNumber
                }
            ],
            order.PaymentMethod == CardPayment ? PaymentMethod.Card : PaymentMethod.Transfer,
            cancellationToken);
        collection.SourceStockDocumentId = order.StockDocumentId;
    }

    /// <summary>
    /// Sprint 8.1: kargolanan pazaryeri siparişini o pazaryerinin carisine borç yazar (tahsilat yok). Pazaryeri dışı
    /// kanalda veya ikinci çağrıda hiçbir şey yapmaz.
    /// </summary>
    public static Task RecordMarketplaceSaleAsync(
        IApplicationDbContext context,
        IPartyLedgerService ledger,
        MarketplaceOrder order,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        return MarketplaceCustomer.IsMarketplace(order.Channel)
            ? RecordAsync(context, ledger, financePosting: null, order, collect: false, now, cancellationToken)
            : Task.CompletedTask;
    }

    /// <summary>
    /// Sprint 8.1: cariye yazılmış pazaryeri satışı kargodan sonra iptal edilirse aynı tutar iade alacağı olarak geri
    /// yazılır. Satış hiç yazılmadıysa veya kanal pazaryeri değilse hiçbir şey yapmaz.
    /// </summary>
    public static async Task ReverseMarketplaceSaleAsync(
        IApplicationDbContext context,
        IPartyLedgerService ledger,
        MarketplaceOrder order,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (!MarketplaceCustomer.IsMarketplace(order.Channel) || order.SaleRecordedAt is null)
        {
            return;
        }

        var total = Total(order);
        if (total <= 0)
        {
            return;
        }

        var customer = await SaleCustomerAsync(context, order, cancellationToken);
        var documentNo = await DocumentNoAsync(context, order, cancellationToken);
        ledger.RecordCustomer(order.CompanyId, customer.Id, CustomerLedgerEntryType.ReturnCredit, DateOnly.FromDateTime(now.LocalDateTime), total,
            new PartyLedgerReference(documentNo, order.StockDocumentId, Note: $"{ChannelTitle(order.Channel)} siparişi iptal {order.OrderNumber}"));
    }

    private static string ChannelTitle(SalesChannel channel) =>
        MarketplaceCustomer.IsMarketplace(channel) ? MarketplaceCustomer.NameFor(channel) : "Vitrin";

    private static async Task<Customer> SaleCustomerAsync(IApplicationDbContext context, MarketplaceOrder order, CancellationToken cancellationToken)
    {
        var customer = MarketplaceCustomer.IsMarketplace(order.Channel)
            ? await MarketplaceCustomer.EnsureAsync(context, order.CompanyId, order.Channel, cancellationToken)
            : await RetailCustomer.EnsureAsync(context, order.CompanyId, cancellationToken);
        if (customer.Id == 0)
        {
            await context.SaveChangesAsync(cancellationToken);
        }

        return customer;
    }

    private static async Task<string> DocumentNoAsync(IApplicationDbContext context, MarketplaceOrder order, CancellationToken cancellationToken)
    {
        return await context.StockDocuments.AsNoTracking()
            .Where(document => document.Id == order.StockDocumentId)
            .Select(document => document.DocumentNo)
            .SingleOrDefaultAsync(cancellationToken) ?? order.OrderNumber;
    }

    /// <summary>Ödemesi alınamayan siparişi iptal eder: satış belgesi geri alınır (stok iade girişiyle döner).</summary>
    public static Task CancelUnpaidAsync(IMarketplaceOrderIngestion ingest, MarketplaceOrder order, CancellationToken cancellationToken)
    {
        return ingest.IngestAsync(new IngestMarketplaceOrderCommand
        {
            OrderNumber = order.OrderNumber,
            Channel = order.Channel,
            CustomerName = order.CustomerName,
            Phone = order.Phone,
            RemoteStatus = MarketplaceOrderStatus.Cancelled,
            Lines = order.Lines.Select(line => new MarketplaceOrderLineInput
            {
                ExternalBarcode = line.ExternalBarcode,
                Quantity = line.Quantity,
                UnitPrice = line.UnitPrice
            }).ToList()
        }, cancellationToken);
    }
}
