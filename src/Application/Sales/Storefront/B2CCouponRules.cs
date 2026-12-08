using Tasko.Domain.Entities;
using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.Storefront;

internal static class B2CCouponRules
{
    public static string Normalize(string? code) => (code ?? string.Empty).Trim().ToUpperInvariant();

    public static string? RejectReason(B2CCoupon? coupon, decimal cartTotal, DateTime utcNow)
    {
        if (coupon is null || !coupon.IsActive)
        {
            return "Kupon geçersiz.";
        }

        if (coupon.ExpiresAt is DateTime expires && expires.ToUniversalTime() < utcNow)
        {
            return "Kuponun süresi dolmuş.";
        }

        if (coupon.UsageLimit > 0 && coupon.UsedCount >= coupon.UsageLimit)
        {
            return "Kupon kullanım limiti dolmuş.";
        }

        if (cartTotal < coupon.MinCartTotal)
        {
            return "Sepet tutarı kupon için yetersiz.";
        }

        return null;
    }

    public static decimal Discount(B2CCoupon coupon, decimal cartTotal)
    {
        var raw = coupon.DiscountType == CouponDiscountType.Percentage
            ? decimal.Round(cartTotal * coupon.DiscountValue / 100m, 2, MidpointRounding.AwayFromZero)
            : coupon.DiscountValue;
        if (raw < 0)
        {
            return 0m;
        }

        return raw > cartTotal ? cartTotal : raw;
    }
}
