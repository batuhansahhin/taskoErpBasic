using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.Storefront.Carriers;

public record CarrierDto(int Id, string Name, string? TrackingUrlTemplate, bool IsActive, bool IsDefault, string? TaxNumber = null);

[Authorize(Roles = RoleSets.Channels)]
public record GetCarriersQuery : IRequest<IReadOnlyList<CarrierDto>>;

/// <summary>Taşıyıcı ekler (Id boş) veya günceller. Varsayılan seçilen taşıyıcı aktif olmalıdır; diğerlerinin varsayılanı kalkar.</summary>
[Authorize(Roles = RoleSets.Channels)]
public record SaveCarrierCommand : IRequest<CarrierDto>
{
    public int? Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public string? TrackingUrlTemplate { get; init; }

    /// <summary>E-arşiv internet satışı faturası için VKN (10 hane) veya TCKN (11 hane).</summary>
    public string? TaxNumber { get; init; }

    public bool IsActive { get; init; } = true;

    public bool IsDefault { get; init; }
}

/// <summary>Kargolu, henüz sevk edilmemiş vitrin siparişinin taşıyıcısını değiştirir.</summary>
[Authorize(Roles = RoleSets.Channels)]
public record SetB2COrderCarrierCommand(int OrderId, int CarrierId) : IRequest;

public class SaveCarrierCommandValidator : AbstractValidator<SaveCarrierCommand>
{
    public SaveCarrierCommandValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(80).WithMessage("Taşıyıcı adı zorunludur (en çok 80 karakter).");
        RuleFor(command => command.TrackingUrlTemplate).MaximumLength(300)
            .Must(value => string.IsNullOrWhiteSpace(value)
                || (Uri.TryCreate(value.Replace(Carrier.TrackingCodeToken, "x", StringComparison.Ordinal), UriKind.Absolute, out var uri)
                    && uri.Scheme is "http" or "https"
                    && value.Contains(Carrier.TrackingCodeToken, StringComparison.Ordinal)))
            .WithMessage($"Takip linki http(s) ile başlamalı ve {Carrier.TrackingCodeToken} içermeli.");
        RuleFor(command => command.TaxNumber)
            .Must(value => string.IsNullOrWhiteSpace(value) || (value.Trim() is { Length: 10 or 11 } trimmed && trimmed.All(char.IsAsciiDigit)))
            .WithMessage("Taşıyıcı VKN 10, TCKN 11 haneli ve yalnız rakam olmalı.");
        RuleFor(command => command.IsDefault).Must((command, isDefault) => !isDefault || command.IsActive)
            .WithMessage("Pasif taşıyıcı varsayılan olamaz.");
    }
}

public class GetCarriersQueryHandler : IRequestHandler<GetCarriersQuery, IReadOnlyList<CarrierDto>>
{
    private readonly IApplicationDbContext _context;

    public GetCarriersQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<CarrierDto>> Handle(GetCarriersQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        return await _context.Carriers.AsNoTracking()
            .Where(carrier => carrier.CompanyId == companyId)
            .OrderByDescending(carrier => carrier.IsDefault)
            .ThenBy(carrier => carrier.Name)
            .Select(carrier => new CarrierDto(carrier.Id, carrier.Name, carrier.TrackingUrlTemplate, carrier.IsActive, carrier.IsDefault, carrier.TaxNumber))
            .ToListAsync(cancellationToken);
    }
}

public class SaveCarrierCommandHandler : IRequestHandler<SaveCarrierCommand, CarrierDto>
{
    private readonly IApplicationDbContext _context;

    public SaveCarrierCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<CarrierDto> Handle(SaveCarrierCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var name = request.Name.Trim();
        if (await _context.Carriers.AnyAsync(carrier => carrier.CompanyId == companyId && carrier.Name == name && carrier.Id != request.Id, cancellationToken))
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Name), "Bu adla bir taşıyıcı zaten var.")]);
        }

        Carrier carrier;
        if (request.Id is int id)
        {
            carrier = await _context.Carriers.SingleOrDefaultAsync(item => item.Id == id && item.CompanyId == companyId, cancellationToken)
                ?? throw new ValidationException([new ValidationFailure(nameof(request.Id), "Taşıyıcı bulunamadı.")]);
        }
        else
        {
            carrier = new Carrier { CompanyId = companyId };
            _context.Carriers.Add(carrier);
        }

        carrier.Name = name;
        carrier.TrackingUrlTemplate = string.IsNullOrWhiteSpace(request.TrackingUrlTemplate) ? null : request.TrackingUrlTemplate.Trim();
        carrier.TaxNumber = string.IsNullOrWhiteSpace(request.TaxNumber) ? null : request.TaxNumber.Trim();
        carrier.IsActive = request.IsActive;
        carrier.IsDefault = request.IsDefault;
        if (request.IsDefault)
        {
            var others = await _context.Carriers
                .Where(item => item.CompanyId == companyId && item.IsDefault && item.Id != carrier.Id)
                .ToListAsync(cancellationToken);
            others.ForEach(item => item.IsDefault = false);
        }

        await _context.SaveChangesAsync(cancellationToken);
        return new CarrierDto(carrier.Id, carrier.Name, carrier.TrackingUrlTemplate, carrier.IsActive, carrier.IsDefault, carrier.TaxNumber);
    }
}

public class SetB2COrderCarrierCommandHandler : IRequestHandler<SetB2COrderCarrierCommand>
{
    private readonly IApplicationDbContext _context;

    public SetB2COrderCarrierCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task Handle(SetB2COrderCarrierCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var order = await _context.MarketplaceOrders
            .SingleOrDefaultAsync(item => item.Id == request.OrderId && item.CompanyId == companyId && item.Channel == SalesChannel.B2C, cancellationToken)
            ?? throw new ValidationException([new ValidationFailure(nameof(request.OrderId), "Sipariş bulunamadı.")]);
        if (order.DeliveryMethod != DeliveryMethod.Cargo)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.OrderId), "Mağazadan teslim siparişe taşıyıcı atanmaz.")]);
        }

        if (order.Status is MarketplaceOrderStatus.Shipped or MarketplaceOrderStatus.Cancelled)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.OrderId), "Sevk edilmiş veya iptal edilmiş siparişin taşıyıcısı değişmez.")]);
        }

        if (!await _context.Carriers.AnyAsync(carrier => carrier.Id == request.CarrierId && carrier.CompanyId == companyId && carrier.IsActive, cancellationToken))
        {
            throw new ValidationException([new ValidationFailure(nameof(request.CarrierId), "Taşıyıcı bulunamadı veya pasif.")]);
        }

        order.CarrierId = request.CarrierId;
        await _context.SaveChangesAsync(cancellationToken);
    }
}
