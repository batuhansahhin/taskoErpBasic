using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;

namespace Tasko.Application.Parties.Customers;

/// <summary>
/// Sprint 8.1: pazaryeri başına tek müşteri carisi (Trendyol, Hepsiburada, Çiçeksepeti). Kargolanan pazaryeri
/// siparişinin tutarı bu cariye borç yazılır; para hakedişle gelir. Kart sabit koduyla bulunur, ilk ihtiyaçta açılır.
/// </summary>
internal static class MarketplaceCustomer
{
    public static bool IsMarketplace(SalesChannel channel) =>
        channel is SalesChannel.Trendyol or SalesChannel.Hepsiburada or SalesChannel.Ciceksepeti;

    public static string CodeFor(SalesChannel channel) => channel switch
    {
        SalesChannel.Trendyol => "PZR-TRENDYOL",
        SalesChannel.Hepsiburada => "PZR-HEPSIBURADA",
        SalesChannel.Ciceksepeti => "PZR-CICEKSEPETI",
        _ => throw new ArgumentOutOfRangeException(nameof(channel), channel, "Pazaryeri kanalı değil.")
    };

    public static string NameFor(SalesChannel channel) => channel switch
    {
        SalesChannel.Trendyol => "Trendyol",
        SalesChannel.Hepsiburada => "Hepsiburada",
        SalesChannel.Ciceksepeti => "Çiçeksepeti",
        _ => throw new ArgumentOutOfRangeException(nameof(channel), channel, "Pazaryeri kanalı değil.")
    };

    /// <summary>Kartı bulur, yoksa ekler (kaydetmez; çağıran kaydeder).</summary>
    public static async Task<Customer> EnsureAsync(IApplicationDbContext context, int companyId, SalesChannel channel, CancellationToken cancellationToken)
    {
        var code = CodeFor(channel);
        var existing = context.Customers.Local.SingleOrDefault(card => card.CompanyId == companyId && card.Code == code)
            ?? await context.Customers.SingleOrDefaultAsync(card => card.CompanyId == companyId && card.Code == code, cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var name = NameFor(channel);
        var customer = new Customer
        {
            CompanyId = companyId,
            Code = code,
            Name = name,
            Title = name,
            PartyKind = PartyKind.Company,
            UsedOnInvoice = false,
            Note = $"Sistem kartı: {name} pazaryeri satış alacağı ve hakedişi."
        };
        context.Customers.Add(customer);
        return customer;
    }
}
