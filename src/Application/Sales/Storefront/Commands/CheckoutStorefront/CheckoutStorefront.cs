using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Sales.Campaigns;
using Tasko.Application.Sales.ChannelSales;
using Tasko.Application.Sales.Marketplace.Commands.IngestMarketplaceOrder;
using Tasko.Application.Sales.Storefront;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.Storefront.Commands.CheckoutStorefront;

public record CheckoutStorefrontCommand : IRequest<MarketplaceOrderResultDto>
{
    public string CustomerName { get; init; } = string.Empty;

    public string? Phone { get; init; }

    public string? City { get; init; }

    public string? District { get; init; }

    public string? Address { get; init; }

    public string? PaymentMethod { get; init; }

    /// <summary>Kargo (varsayılan) veya mağazadan teslim; mağazadan teslimde kargo ücreti alınmaz.</summary>
    public DeliveryMethod DeliveryMethod { get; init; } = DeliveryMethod.Cargo;

    public string? CouponCode { get; init; }

    public bool WantGiftPackage { get; init; }

    public string? GiftNote { get; init; }

    public string? InvoiceType { get; init; }

    public string? TaxId { get; init; }

    public string? CompanyTitle { get; init; }

    public int? AddressId { get; init; }

    public List<StorefrontCheckoutLine> Lines { get; init; } = [];

    /// <summary>Müşteri IP'si; istekten endpoint doldurur (gövdeden gelen değer kullanılmaz). Kart sağlayıcısı ister.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? ClientIp { get; init; }
}

public record StorefrontCheckoutLine
{
    public string Slug { get; init; } = string.Empty;

    public decimal Quantity { get; init; }
}

public class CheckoutStorefrontCommandValidator : AbstractValidator<CheckoutStorefrontCommand>
{
    public CheckoutStorefrontCommandValidator(IPortalUser portal)
    {
        RuleFor(command => command.CustomerName).MaximumLength(200)
            .Must((command, value) => !string.IsNullOrWhiteSpace(value) || portal.StorefrontCustomerIdOrNull is > 0 || command.AddressId is > 0)
            .WithMessage("Müşteri adı zorunludur.");
        RuleFor(command => command.Phone).MaximumLength(32);
        RuleFor(command => command.City).MaximumLength(80)
            .Must((command, value) => !string.IsNullOrWhiteSpace(value) || command.AddressId is > 0 || command.DeliveryMethod == DeliveryMethod.StorePickup)
            .WithMessage("İl zorunludur.");
        RuleFor(command => command.DeliveryMethod).IsInEnum().WithMessage("Teslimat şekli geçersiz.");
        RuleFor(command => command.District).MaximumLength(80);
        RuleFor(command => command.Address).MaximumLength(300);
        RuleFor(command => command.PaymentMethod)
            .Must(value => string.IsNullOrWhiteSpace(value) || value is "Kapıda Ödeme" or "Havale-EFT" or "Kredi Kartı")
            .WithMessage("Ödeme tipi Kapıda Ödeme, Havale-EFT veya Kredi Kartı olmalı.");
        RuleFor(command => command.CouponCode).MaximumLength(40);
        RuleFor(command => command.GiftNote).MaximumLength(120);
        RuleFor(command => command.InvoiceType)
            .Must(value => string.IsNullOrWhiteSpace(value) || value is "Bireysel" or "Kurumsal")
            .WithMessage("Fatura tipi Bireysel veya Kurumsal olmalı.");
        RuleFor(command => command.TaxId).MaximumLength(11)
            .Must((command, value) =>
            {
                if (!string.Equals(command.InvoiceType?.Trim(), "Kurumsal", StringComparison.Ordinal))
                {
                    return true;
                }

                var digits = new string((value ?? string.Empty).Where(char.IsDigit).ToArray());
                return digits.Length is 10 or 11;
            })
            .WithMessage("Kurumsal fatura için geçerli vergi / TCKN girin.");
        RuleFor(command => command.CompanyTitle).MaximumLength(200)
            .Must((command, value) =>
                !string.Equals(command.InvoiceType?.Trim(), "Kurumsal", StringComparison.Ordinal)
                || !string.IsNullOrWhiteSpace(value))
            .WithMessage("Kurumsal fatura için unvan zorunludur.");
        RuleFor(command => command.Lines).NotEmpty().WithMessage("Sepet boş olamaz.");
        RuleForEach(command => command.Lines).ChildRules(line =>
        {
            line.RuleFor(item => item.Slug).NotEmpty().MaximumLength(150).WithMessage("Ürün adresi zorunludur.");
            line.RuleFor(item => item.Quantity).GreaterThan(0).WithMessage("Miktar sıfırdan büyük olmalı.");
        });
    }
}

public class CheckoutStorefrontCommandHandler : IRequestHandler<CheckoutStorefrontCommand, MarketplaceOrderResultDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IMarketplaceOrderIngestion _ingest;
    private readonly ICardPaymentGateway _cardPayments;
    private readonly TimeProvider _timeProvider;
    private readonly IPortalUser _portal;

    public CheckoutStorefrontCommandHandler(
        IApplicationDbContext context,
        IMarketplaceOrderIngestion ingest,
        ICardPaymentGateway cardPayments,
        TimeProvider timeProvider,
        IPortalUser portal)
    {
        _portal = portal;
        _context = context;
        _ingest = ingest;
        _cardPayments = cardPayments;
        _timeProvider = timeProvider;
    }

    /// <summary>
    /// Sipariş, satış belgesi (stok), kupon kullanımı ve ödeme oturumu tek transaction'da yazılır; biri başarısızsa
    /// hiçbiri kalmaz (yarım sipariş oluşmaz).
    /// </summary>
    public async Task<MarketplaceOrderResultDto> Handle(CheckoutStorefrontCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        if (ChannelSalePosting.CollectsToBank(request.PaymentMethod?.Trim()))
        {
            await ChannelSalePosting.RequireCollectionBankAsync(_context, companyId, cancellationToken);
        }

        MarketplaceOrderResultDto? result = null;
        await _context.ExecuteInTransactionAsync(async token => result = await PlaceAsync(request, companyId, token), cancellationToken);
        return result!;
    }

    private async Task<MarketplaceOrderResultDto> PlaceAsync(CheckoutStorefrontCommand request, int companyId, CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var customerName = request.CustomerName.Trim();
        var phone = request.Phone;
        var city = request.City;
        var district = request.District;
        var address = request.Address;
        int? storefrontCustomerId = null;
        string? customerEmail = null;

        // Misafir alışverişe izin verilir; geçerli müşteri token'ı varsa sipariş müşteriye bağlanır.
        if (_portal.StorefrontCustomerIdOrNull is int customerId)
        {
            var customer = await _context.StorefrontCustomers
                .Include(item => item.Addresses)
                .SingleOrDefaultAsync(item => item.Id == customerId && item.CompanyId == companyId, cancellationToken);
            Guard.Against.NotFound(customerId, customer);
            storefrontCustomerId = customer.Id;
            customerEmail = customer.Email;
            if (string.IsNullOrWhiteSpace(customerName))
            {
                customerName = customer.FullName;
            }

            if (string.IsNullOrWhiteSpace(phone))
            {
                phone = customer.Phone;
            }

            if (request.AddressId is int addressId)
            {
                var saved = customer.Addresses.SingleOrDefault(item => item.Id == addressId);
                Guard.Against.NotFound(addressId, saved);
                customerName = saved.RecipientName;
                phone = saved.Phone ?? phone;
                city = saved.City;
                district = saved.District;
                address = saved.FullAddress;
            }
        }

        var coupon = await ReserveCouponAsync(request.CouponCode, request.Lines, now, cancellationToken);
        var orderNumber = $"B2C-{now:yyyyMMddHHmmssfff}";
        var created = await _ingest.IngestAsync(new IngestMarketplaceOrderCommand
        {
            OrderNumber = orderNumber,
            Channel = SalesChannel.B2C,
            CustomerName = customerName,
            Phone = phone,
            City = city,
            District = district,
            Address = DeliveryNote(address, request.PaymentMethod, request.WantGiftPackage, request.GiftNote),
            Lines = request.Lines.Select(line => new MarketplaceOrderLineInput
            {
                ExternalBarcode = line.Slug.Trim(),
                Quantity = line.Quantity
            }).ToList()
        }, cancellationToken);

        var company = await _context.Companies.AsNoTracking().SingleAsync(item => item.Id == companyId, cancellationToken);
        var pickup = request.DeliveryMethod == DeliveryMethod.StorePickup;
        if (pickup && !company.B2CStorePickupEnabled)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.DeliveryMethod), "Mağazadan teslim seçeneği kapalı.")]);
        }

        // Kargolu siparişe firmanın varsayılan (aktif) taşıyıcısı atanır; panelden sevk öncesi değiştirilebilir.
        var carrierId = pickup
            ? null
            : await _context.Carriers.AsNoTracking()
                .Where(carrier => carrier.CompanyId == companyId && carrier.IsActive && carrier.IsDefault)
                .Select(carrier => (int?)carrier.Id)
                .FirstOrDefaultAsync(cancellationToken);
        var shipping = !pickup && company.B2CFreeShippingThreshold > 0 && created.Total < company.B2CFreeShippingThreshold
            ? company.B2CShippingFee
            : 0m;
        var discount = 0m;
        if (created.Id > 0)
        {
            if (coupon is not null && B2CCouponRules.RejectReason(coupon, created.Total, now) is null)
            {
                discount = B2CCouponRules.Discount(coupon, created.Total);
                coupon.UsedCount += 1;
            }

            var order = await _context.MarketplaceOrders.SingleAsync(item => item.Id == created.Id, cancellationToken);
            order.ShippingFee = shipping;
            order.DeliveryMethod = request.DeliveryMethod;
            order.CarrierId = carrierId;
            order.PaymentMethod = string.IsNullOrWhiteSpace(request.PaymentMethod) ? null : request.PaymentMethod.Trim();
            order.CouponCode = coupon?.Code;
            order.DiscountAmount = discount;
            order.WantGiftPackage = request.WantGiftPackage;
            order.GiftNote = string.IsNullOrWhiteSpace(request.GiftNote) ? null : request.GiftNote.Trim();
            order.InvoiceType = string.IsNullOrWhiteSpace(request.InvoiceType) ? "Bireysel" : request.InvoiceType.Trim();
            order.TaxId = string.IsNullOrWhiteSpace(request.TaxId) ? null : new string(request.TaxId.Where(char.IsDigit).ToArray());
            order.CompanyTitle = string.IsNullOrWhiteSpace(request.CompanyTitle) ? null : request.CompanyTitle.Trim();
            order.StorefrontCustomerId = storefrontCustomerId;
            await _context.SaveChangesAsync(cancellationToken);
        }

        var total = created.Total - discount + shipping;
        var paymentMethod = request.PaymentMethod?.Trim();
        var transfer = string.Equals(paymentMethod, "Havale-EFT", StringComparison.Ordinal);
        string? paymentRedirect = null;
        var paymentStatus = PaymentStatus.None;
        if (string.Equals(paymentMethod, "Kredi Kartı", StringComparison.Ordinal))
        {
            var order = await _context.MarketplaceOrders
                .Include(item => item.Lines)
                .ThenInclude(line => line.StockCard)
                .SingleAsync(item => item.Id == created.Id, cancellationToken);
            var fullAddress = string.Join(", ", new[] { address, district, city }.Where(part => !string.IsNullOrWhiteSpace(part)).Select(part => part!.Trim()));
            var session = await _cardPayments.StartAsync(
                new CardPaymentRequest(
                    order.Id,
                    order.OrderNumber,
                    total,
                    order.CustomerName,
                    customerEmail ?? company.ContactEmail,
                    "/odeme/kart-sonuc",
                    phone,
                    fullAddress,
                    request.ClientIp,
                    order.Lines.Select(line => new CardPaymentBasketItem(line.StockCard.Name, line.UnitPrice, line.Quantity)).ToList()),
                cancellationToken);
            order.PaymentStatus = PaymentStatus.Pending;
            order.PaymentToken = session.Token;
            paymentStatus = PaymentStatus.Pending;
            paymentRedirect = session.RedirectUrl;
            await _context.SaveChangesAsync(cancellationToken);
        }

        return new MarketplaceOrderResultDto
        {
            Id = created.Id,
            OrderNumber = created.OrderNumber,
            DocumentNo = created.DocumentNo,
            Total = total,
            ShippingFee = shipping,
            DiscountAmount = discount,
            BankAccountInfo = transfer ? company.B2CBankAccountInfo : null,
            Status = created.Status,
            PaymentRedirectUrl = paymentRedirect,
            PaymentStatus = paymentStatus
        };
    }

    private async Task<B2CCoupon?> ReserveCouponAsync(
        string? code,
        IReadOnlyList<StorefrontCheckoutLine> lines,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        var normalized = B2CCouponRules.Normalize(code);
        if (normalized.Length == 0)
        {
            return null;
        }

        var coupon = await _context.B2CCoupons.SingleOrDefaultAsync(item => item.Code == normalized, cancellationToken);
        var goods = await QuoteGoodsAsync(lines, cancellationToken);
        var reason = B2CCouponRules.RejectReason(coupon, goods, utcNow);
        if (reason is not null)
        {
            throw new ValidationException([new ValidationFailure(nameof(CheckoutStorefrontCommand.CouponCode), reason)]);
        }

        return coupon;
    }

    private async Task<decimal> QuoteGoodsAsync(IReadOnlyList<StorefrontCheckoutLine> lines, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var cards = await _context.StockCards.AsNoTracking()
            .Where(card => card.CompanyId == companyId && card.IsActive && card.IsPublishedOnB2C)
            .ToListAsync(cancellationToken);
        var ids = cards.Select(card => card.Id).ToList();
        var utcNow = _timeProvider.GetUtcNow();
        var campaigns = await CampaignCatalog.LoadActiveAsync(_context, companyId, CampaignChannelScope.B2COnly, utcNow, cancellationToken);
        var onHand = await CampaignCatalog.OnHandByCardAsync(_context, companyId, ids, cancellationToken);
        decimal goods = 0m;
        foreach (var line in lines)
        {
            var key = line.Slug.Trim();
            var card = cards.FirstOrDefault(item =>
                string.Equals(item.Slug, key, StringComparison.OrdinalIgnoreCase)
                || string.Equals(item.Barcode, key, StringComparison.OrdinalIgnoreCase));
            if (card is null)
            {
                throw new ValidationException([new ValidationFailure(nameof(CheckoutStorefrontCommand.Lines), $"Ürün vitrinde yok: {key}")]);
            }

            var list = StorefrontCatalog.SalePrice(card);
            goods += CampaignPricing.ApplyBest(list, card, campaigns, onHand, utcNow, CampaignChannelScope.B2COnly).SalePrice * line.Quantity;
        }

        return goods;
    }

    private static string? DeliveryNote(string? address, string? paymentMethod, bool wantGiftPackage, string? giftNote)
    {
        var payment = string.IsNullOrWhiteSpace(paymentMethod) ? null : $"Ödeme: {paymentMethod.Trim()}";
        var gift = wantGiftPackage ? "Hediye paketi" : null;
        var message = string.IsNullOrWhiteSpace(giftNote) ? null : $"Hediye notu: {giftNote.Trim()}";
        var note = string.Join(" / ", new[] { address?.Trim(), payment, gift, message }.Where(part => !string.IsNullOrWhiteSpace(part)));
        if (string.IsNullOrWhiteSpace(note))
        {
            return null;
        }

        return note.Length <= 300 ? note : note[..300];
    }
}
