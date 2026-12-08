using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Sales.Storefront;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.Storefront.Commands.CreateB2CCoupon;

[Authorize(Roles = RoleSets.Channels)]
public record CreateB2CCouponCommand : IRequest<B2CCouponDto>
{
    public string Code { get; init; } = string.Empty;

    public CouponDiscountType DiscountType { get; init; }

    public decimal DiscountValue { get; init; }

    public decimal MinCartTotal { get; init; }

    public int UsageLimit { get; init; }

    public DateTime? ExpiresAt { get; init; }

    public bool IsActive { get; init; } = true;
}

public class B2CCouponDto
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public CouponDiscountType DiscountType { get; init; }

    public decimal DiscountValue { get; init; }

    public decimal MinCartTotal { get; init; }

    public int UsageLimit { get; init; }

    public int UsedCount { get; init; }

    public DateTime? ExpiresAt { get; init; }

    public bool IsActive { get; init; }
}

public class CreateB2CCouponCommandValidator : AbstractValidator<CreateB2CCouponCommand>
{
    public CreateB2CCouponCommandValidator()
    {
        RuleFor(command => command.Code).NotEmpty().MaximumLength(40).WithMessage("Kupon kodu zorunludur.");
        RuleFor(command => command.DiscountValue).GreaterThan(0).WithMessage("İndirim tutarı sıfırdan büyük olmalı.");
        RuleFor(command => command.DiscountValue)
            .LessThanOrEqualTo(100)
            .When(command => command.DiscountType == CouponDiscountType.Percentage)
            .WithMessage("Yüzde indirim 100'ü geçemez.");
        RuleFor(command => command.MinCartTotal).GreaterThanOrEqualTo(0).WithMessage("Minimum sepet tutarı negatif olamaz.");
        RuleFor(command => command.UsageLimit).GreaterThanOrEqualTo(0).WithMessage("Kullanım limiti negatif olamaz.");
    }
}

public class CreateB2CCouponCommandHandler : IRequestHandler<CreateB2CCouponCommand, B2CCouponDto>
{
    private readonly IApplicationDbContext _context;

    public CreateB2CCouponCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<B2CCouponDto> Handle(CreateB2CCouponCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var code = B2CCouponRules.Normalize(request.Code);
        var exists = await _context.B2CCoupons.AnyAsync(item => item.Code == code, cancellationToken);
        if (exists)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Code), "Bu kupon kodu zaten var.")]);
        }

        var coupon = new B2CCoupon
        {
            CompanyId = companyId,
            Code = code,
            DiscountType = request.DiscountType,
            DiscountValue = request.DiscountValue,
            MinCartTotal = request.MinCartTotal,
            UsageLimit = request.UsageLimit,
            ExpiresAt = request.ExpiresAt,
            IsActive = request.IsActive
        };
        _context.B2CCoupons.Add(coupon);
        await _context.SaveChangesAsync(cancellationToken);
        return B2CCouponMap.From(coupon);
    }
}

[Authorize(Roles = RoleSets.Channels)]
public record SetB2CCouponActiveCommand : IRequest<B2CCouponDto>
{
    public int Id { get; init; }

    public bool IsActive { get; init; }
}

public class SetB2CCouponActiveCommandHandler : IRequestHandler<SetB2CCouponActiveCommand, B2CCouponDto>
{
    private readonly IApplicationDbContext _context;

    public SetB2CCouponActiveCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<B2CCouponDto> Handle(SetB2CCouponActiveCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var coupon = await _context.B2CCoupons
            .SingleOrDefaultAsync(item => item.Id == request.Id && item.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(request.Id, coupon);
        coupon.IsActive = request.IsActive;
        await _context.SaveChangesAsync(cancellationToken);
        return B2CCouponMap.From(coupon);
    }
}

internal static class B2CCouponMap
{
    public static B2CCouponDto From(B2CCoupon coupon)
    {
        return new B2CCouponDto
        {
            Id = coupon.Id,
            Code = coupon.Code,
            DiscountType = coupon.DiscountType,
            DiscountValue = coupon.DiscountValue,
            MinCartTotal = coupon.MinCartTotal,
            UsageLimit = coupon.UsageLimit,
            UsedCount = coupon.UsedCount,
            ExpiresAt = coupon.ExpiresAt,
            IsActive = coupon.IsActive
        };
    }
}
