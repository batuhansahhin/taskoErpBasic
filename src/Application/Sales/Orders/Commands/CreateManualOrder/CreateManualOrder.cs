using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Sales.Marketplace.Commands.IngestMarketplaceOrder;
using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.Orders.Commands.CreateManualOrder;

[Authorize(Roles = RoleSets.Channels)]
public record CreateManualOrderCommand : IRequest<MarketplaceOrderResultDto>
{
    public SalesChannel Channel { get; init; }

    public string? OrderNumber { get; init; }

    public string CustomerName { get; init; } = string.Empty;

    public string? Phone { get; init; }

    public string? City { get; init; }

    public string? District { get; init; }

    public string? Address { get; init; }

    public string? CargoTrackingCode { get; init; }

    public List<ManualOrderLine> Lines { get; init; } = [];
}

public record ManualOrderLine
{
    public string Barcode { get; init; } = string.Empty;

    public decimal Quantity { get; init; }

    public decimal? UnitPrice { get; init; }
}

public class CreateManualOrderCommandValidator : AbstractValidator<CreateManualOrderCommand>
{
    public CreateManualOrderCommandValidator()
    {
        RuleFor(command => command.Channel)
            .Must(channel => channel is SalesChannel.Trendyol or SalesChannel.Hepsiburada or SalesChannel.Ciceksepeti)
            .WithMessage("Kanal Trendyol, Hepsiburada veya Çiçeksepeti olmalı.");
        RuleFor(command => command.CustomerName).NotEmpty().MaximumLength(200).WithMessage("Müşteri adı zorunludur.");
        RuleFor(command => command.OrderNumber).MaximumLength(64);
        RuleFor(command => command.Phone).MaximumLength(32);
        RuleFor(command => command.City).MaximumLength(80);
        RuleFor(command => command.District).MaximumLength(80);
        RuleFor(command => command.Address).MaximumLength(300);
        RuleFor(command => command.CargoTrackingCode).MaximumLength(64);
        RuleFor(command => command.Lines).NotEmpty().WithMessage("Sipariş satırı zorunludur.");
        RuleForEach(command => command.Lines).ChildRules(line =>
        {
            line.RuleFor(item => item.Barcode).NotEmpty().WithMessage("Barkod zorunludur.");
            line.RuleFor(item => item.Quantity).GreaterThan(0).WithMessage("Miktar sıfırdan büyük olmalı.");
        });
    }
}

public class CreateManualOrderCommandHandler : IRequestHandler<CreateManualOrderCommand, MarketplaceOrderResultDto>
{
    private readonly IApplicationDbContext _context;
    private readonly ISender _sender;

    public CreateManualOrderCommandHandler(IApplicationDbContext context, ISender sender)
    {
        _context = context;
        _sender = sender;
    }

    public async Task<MarketplaceOrderResultDto> Handle(CreateManualOrderCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var orderNumber = string.IsNullOrWhiteSpace(request.OrderNumber)
            ? await ManualOrderNumbers.NextAsync(_context, companyId, cancellationToken)
            : request.OrderNumber.Trim();
        return await _sender.Send(new IngestMarketplaceOrderCommand
        {
            OrderNumber = orderNumber,
            Channel = request.Channel,
            CustomerName = request.CustomerName,
            Phone = request.Phone,
            City = request.City,
            District = request.District,
            Address = request.Address,
            CargoTrackingCode = request.CargoTrackingCode,
            Lines = request.Lines.Select(line => new MarketplaceOrderLineInput
            {
                ExternalBarcode = line.Barcode.Trim(),
                Quantity = line.Quantity,
                UnitPrice = line.UnitPrice
            }).ToList()
        }, cancellationToken);
    }
}
