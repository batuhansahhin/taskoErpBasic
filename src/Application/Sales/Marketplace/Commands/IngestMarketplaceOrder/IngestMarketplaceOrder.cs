using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Inventory;
using Tasko.Application.Sales.Campaigns;
using Tasko.Application.Sales.Marketplace;
using Tasko.Application.Inventory.StockEntries;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Exceptions;
using Tasko.Domain.Inventory;
using Tasko.Domain.Sales;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.Marketplace.Commands.IngestMarketplaceOrder;

[Authorize(Roles = RoleSets.Channels)]
public record IngestMarketplaceOrderCommand : IRequest<MarketplaceOrderResultDto>
{
    public string? OrderNumber { get; init; }

    public SalesChannel Channel { get; init; }

    public DateOnly? OrderDate { get; init; }

    public string CustomerName { get; init; } = string.Empty;

    public string? Phone { get; init; }

    public string? City { get; init; }

    public string? District { get; init; }

    public string? Address { get; init; }

    public string? CargoTrackingCode { get; init; }

    public MarketplaceOrderStatus? RemoteStatus { get; init; }

    public List<MarketplaceOrderLineInput> Lines { get; init; } = [];
}

public record MarketplaceOrderLineInput
{
    public string ExternalBarcode { get; init; } = string.Empty;

    public decimal Quantity { get; init; }

    public decimal? UnitPrice { get; init; }
}

public class MarketplaceOrderResultDto
{
    public int Id { get; init; }

    public string OrderNumber { get; init; } = string.Empty;

    public string DocumentNo { get; init; } = string.Empty;

    public decimal Total { get; init; }

    public decimal ShippingFee { get; init; }

    public decimal DiscountAmount { get; init; }

    public string? BankAccountInfo { get; init; }

    public MarketplaceOrderStatus Status { get; init; }

    public string? PaymentRedirectUrl { get; init; }

    public PaymentStatus PaymentStatus { get; init; }
}

public class IngestMarketplaceOrderCommandValidator : AbstractValidator<IngestMarketplaceOrderCommand>
{
    public IngestMarketplaceOrderCommandValidator()
    {
        RuleFor(command => command.Channel)
            .Must(channel => channel is SalesChannel.Trendyol or SalesChannel.Hepsiburada or SalesChannel.Ciceksepeti or SalesChannel.B2C)
            .WithMessage("Sipariş kanalı pazaryeri olmalı.");
        RuleFor(command => command.CustomerName)
            .NotEmpty()
            .WithMessage("Müşteri adı zorunludur.")
            .MaximumLength(200);
        RuleFor(command => command.OrderNumber).MaximumLength(64);
        RuleFor(command => command.Phone).MaximumLength(32);
        RuleFor(command => command.City).MaximumLength(80);
        RuleFor(command => command.District).MaximumLength(80);
        RuleFor(command => command.Address).MaximumLength(300);
        RuleFor(command => command.CargoTrackingCode).MaximumLength(64);
        RuleFor(command => command.Lines)
            .NotEmpty()
            .WithMessage("Sipariş satırı zorunludur.");
        RuleForEach(command => command.Lines).ChildRules(line =>
        {
            line.RuleFor(item => item.ExternalBarcode)
                .NotEmpty()
                .WithMessage("Pazaryeri barkodu zorunludur.");
            line.RuleFor(item => item.Quantity)
                .GreaterThan(0)
                .WithMessage("Miktar sıfırdan büyük olmalı.");
        });
    }
}

public class IngestMarketplaceOrderCommandHandler : IRequestHandler<IngestMarketplaceOrderCommand, MarketplaceOrderResultDto>
{
    private readonly IMarketplaceOrderIngestion _ingestion;

    public IngestMarketplaceOrderCommandHandler(IMarketplaceOrderIngestion ingestion) => _ingestion = ingestion;

    public Task<MarketplaceOrderResultDto> Handle(IngestMarketplaceOrderCommand request, CancellationToken cancellationToken)
        => _ingestion.IngestAsync(request, cancellationToken);
}
