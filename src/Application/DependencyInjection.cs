using System.Reflection;
using Tasko.Application.Common.Behaviours;
using Microsoft.Extensions.Hosting;

namespace Microsoft.Extensions.DependencyInjection;

public static class DependencyInjection
{
    public static void AddApplicationServices(this IHostApplicationBuilder builder)
    {
        builder.Services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());
        builder.Services.AddScoped<Tasko.Application.Sales.ChannelSales.CardPaymentExpiry>();
        builder.Services.AddScoped<Tasko.Application.Sales.ChannelSales.CardPaymentOutcome>();
        builder.Services.AddScoped<Tasko.Application.Parties.IPartyLedgerService, Tasko.Application.Parties.PartyLedgerService>();
        builder.Services.AddScoped<Tasko.Application.Inventory.IStockPostingService, Tasko.Application.Inventory.StockPostingService>();
        builder.Services.AddScoped<Tasko.Application.Finance.FinanceDocuments.IFinancePostingService, Tasko.Application.Finance.FinanceDocuments.FinancePostingService>();
        builder.Services.AddScoped<Tasko.Application.Sales.Marketplace.Commands.IngestMarketplaceOrder.IMarketplaceOrderIngestion,
            Tasko.Application.Sales.Marketplace.Commands.IngestMarketplaceOrder.MarketplaceOrderIngestion>();

        builder.Services.AddMediatR(cfg => {
            cfg.RegisterServicesFromAssembly(Assembly.GetExecutingAssembly());
            cfg.AddOpenRequestPreProcessor(typeof(LoggingBehaviour<>));
            cfg.AddOpenBehavior(typeof(UnhandledExceptionBehaviour<,>));
            cfg.AddOpenBehavior(typeof(AuthorizationBehaviour<,>));
            cfg.AddOpenBehavior(typeof(PortalAuthorizationBehaviour<,>));
            cfg.AddOpenBehavior(typeof(ValidationBehaviour<,>));
            cfg.AddOpenBehavior(typeof(PerformanceBehaviour<,>));
        });
    }
}
