using Tasko.Application.Common.Interfaces;
using Tasko.Application.Sales.Storefront;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.Storefront.Commands.ApplyStorefrontCoupon;

public record ApplyStorefrontCouponCommand : IRequest<StorefrontCouponQuoteDto>
{
    public string Code { get; init; } = string.Empty;

    public decimal CartTotal { get; init; }
}

public class StorefrontCouponQuoteDto
{
    public string Code { get; init; } = string.Empty;

    public decimal CartTotal { get; init; }

    public decimal DiscountAmount { get; init; }

    public decimal PayableGoods { get; init; }
}

public class ApplyStorefrontCouponCommandValidator : AbstractValidator<ApplyStorefrontCouponCommand>
{
    public ApplyStorefrontCouponCommandValidator()
    {
        RuleFor(command => command.Code).NotEmpty().MaximumLength(40).WithMessage("Kupon kodu zorunludur.");
        RuleFor(command => command.CartTotal).GreaterThanOrEqualTo(0).WithMessage("Sepet tutarı negatif olamaz.");
    }
}

public class ApplyStorefrontCouponCommandHandler : IRequestHandler<ApplyStorefrontCouponCommand, StorefrontCouponQuoteDto>
{
    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _timeProvider;

    public ApplyStorefrontCouponCommandHandler(IApplicationDbContext context, TimeProvider timeProvider)
    {
        _context = context;
        _timeProvider = timeProvider;
    }

    public async Task<StorefrontCouponQuoteDto> Handle(ApplyStorefrontCouponCommand request, CancellationToken cancellationToken)
    {
        var code = B2CCouponRules.Normalize(request.Code);
        var coupon = await _context.B2CCoupons.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Code == code, cancellationToken);
        var reason = B2CCouponRules.RejectReason(coupon, request.CartTotal, _timeProvider.GetUtcNow().UtcDateTime);
        if (reason is not null || coupon is null)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Code), reason ?? "Kupon geçersiz.")]);
        }

        var discount = B2CCouponRules.Discount(coupon, request.CartTotal);
        return new StorefrontCouponQuoteDto
        {
            Code = coupon.Code,
            CartTotal = request.CartTotal,
            DiscountAmount = discount,
            PayableGoods = request.CartTotal - discount
        };
    }
}
