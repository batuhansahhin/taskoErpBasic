using Tasko.Domain.Common;
using Tasko.Domain.Enums;

namespace Tasko.Domain.Entities;

public class B2CCoupon : BaseAuditableEntity
{
    public int CompanyId { get; set; }

    public string Code { get; set; } = string.Empty;

    public CouponDiscountType DiscountType { get; set; }

    public decimal DiscountValue { get; set; }

    public decimal MinCartTotal { get; set; }

    public int UsageLimit { get; set; }

    public int UsedCount { get; set; }

    public DateTime? ExpiresAt { get; set; }

    public bool IsActive { get; set; } = true;
}
