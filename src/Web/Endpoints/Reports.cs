using Tasko.Application.Reports.Queries.GetCustomerBalances;
using Tasko.Application.Reports.Queries.GetCustomerExtract;
using Tasko.Application.Reports.Queries.GetInventoryValuation;
using Tasko.Application.Reports.Queries.GetSalesProfit;
using Tasko.Application.Reports.Queries.GetStockExtract;
using Tasko.Application.Reports.Queries.GetSupplierBalances;
using Tasko.Application.Reports.Queries.GetSupplierExtract;
using Tasko.Application.Common.Logging;
using Tasko.Application.SystemLogs;
using Tasko.Domain.Enums;
using Tasko.Infrastructure.Reports;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class Reports : IEndpointGroup
{
    private const string Excel = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.StockReports));
        groupBuilder.MapGet(GetStockExtract, "stock-extract");
        groupBuilder.MapGet(ExportStockExtract, "stock-extract.xlsx");
        groupBuilder.MapGet(GetInventoryValuation, "inventory");
        groupBuilder.MapGet(ExportInventoryValuation, "inventory.xlsx");
        groupBuilder.MapGet(GetSalesProfit, "sales-profit");
        groupBuilder.MapGet(ExportSalesProfit, "sales-profit.xlsx");
        groupBuilder.MapGet(GetCustomerBalances, "customer-balances");
        groupBuilder.MapGet(ExportCustomerBalances, "customer-balances.xlsx");
        groupBuilder.MapGet(GetCustomerExtract, "customer-extract");
        groupBuilder.MapGet(ExportCustomerExtract, "customer-extract.xlsx");
        groupBuilder.MapGet(GetSupplierBalances, "supplier-balances");
        groupBuilder.MapGet(ExportSupplierBalances, "supplier-balances.xlsx");
        groupBuilder.MapGet(GetSupplierExtract, "supplier-extract");
        groupBuilder.MapGet(ExportSupplierExtract, "supplier-extract.xlsx");
    }

    public static async Task<Ok<StockExtractDto>> GetStockExtract(ISender sender, int stockCardId, DateOnly? from, DateOnly? to)
    {
        return TypedResults.Ok(await sender.Send(new GetStockExtractQuery { StockCardId = stockCardId, From = from, To = to }));
    }

    public static async Task<IResult> ExportStockExtract(ISender sender, IAuditTrail audit, int stockCardId, DateOnly? from, DateOnly? to)
    {
        var report = await sender.Send(new GetStockExtractQuery { StockCardId = stockCardId, From = from, To = to });
        var rows = report.Lines.Select(line => (IReadOnlyList<ReportCell>)
        [
            Text(line.DocumentDate.ToString("yyyy-MM-dd")),
            Text(line.DocumentNo),
            Text(line.DocumentTitle),
            Text(line.WarehouseName),
            Number(line.InQuantity),
            Number(line.OutQuantity),
            Number(line.UnitCost),
            Number(line.Balance)
        ]).ToList();
        await audit.RecordExportAsync("reports.stockExtract", "urun-ekstresi.xlsx", rows.Count, "Excel", Filters(("Ürün", stockCardId.ToString(Invariant)), ("Başlangıç", Date(from)), ("Bitiş", Date(to))));
        return File("Urun Ekstresi", ["Tarih", "Fiş", "Tür", "Depo", "Giriş", "Çıkış", "Birim maliyet", "Bakiye"], rows, "urun-ekstresi.xlsx");
    }

    public static async Task<Ok<InventoryValuationDto>> GetInventoryValuation(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetInventoryValuationQuery()));
    }

    public static async Task<IResult> ExportInventoryValuation(ISender sender, IAuditTrail audit)
    {
        var report = await sender.Send(new GetInventoryValuationQuery());
        var rows = report.Items.Select(item => (IReadOnlyList<ReportCell>)
        [
            Text(item.Code),
            Text(item.Name),
            Text(item.Barcode),
            Number(item.OnHand),
            Number(item.UnitCost),
            Number(item.InventoryValue)
        ]).ToList();
        await audit.RecordExportAsync("reports.inventory", "stok-envanter.xlsx", rows.Count, "Excel");
        rows.Add([Text(""), Text("Toplam"), Text(""), Number(report.Items.Sum(item => item.OnHand)), Text(""), Number(report.TotalValue)]);
        return File("Envanter", ["Stok kodu", "Ürün", "Barkod", "Eldeki adet", "Birim maliyet", "Envanter değeri"], rows, "stok-envanter.xlsx");
    }

    public static async Task<Ok<SalesProfitDto>> GetSalesProfit(ISender sender, DateOnly? from, DateOnly? to, SalesChannelGroup? channel)
    {
        return TypedResults.Ok(await sender.Send(new GetSalesProfitQuery { From = from, To = to, Channel = channel ?? SalesChannelGroup.All }));
    }

    public static async Task<IResult> ExportSalesProfit(ISender sender, IAuditTrail audit, DateOnly? from, DateOnly? to, SalesChannelGroup? channel)
    {
        var report = await sender.Send(new GetSalesProfitQuery { From = from, To = to, Channel = channel ?? SalesChannelGroup.All });
        var rows = report.Items.Select(item => (IReadOnlyList<ReportCell>)
        [
            Text(item.Code),
            Text(item.Name),
            Number(item.QuantitySold),
            Number(item.NetSales),
            Number(item.CostOfGoods),
            Number(item.MarketplaceDeduction),
            Number(item.NetProfit)
        ]).ToList();
        await audit.RecordExportAsync("reports.salesProfit", "satis-karlilik.xlsx", rows.Count, "Excel", Filters(("Başlangıç", Date(from)), ("Bitiş", Date(to)), ("Kanal", (channel ?? SalesChannelGroup.All).ToString())));
        rows.Add([Text(""), Text("Toplam"), Number(report.QuantitySold), Number(report.NetSales), Number(report.CostOfGoods), Number(report.MarketplaceDeduction), Number(report.NetProfit)]);
        return File("Karlilik", ["Stok kodu", "Ürün", "Satılan adet", "Net satış", "SMM", "Pazaryeri kesintisi", "Net kâr"], rows, "satis-karlilik.xlsx");
    }

    public static async Task<Ok<CustomerBalanceReportDto>> GetCustomerBalances(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetCustomerBalancesQuery()));
    }

    public static async Task<IResult> ExportCustomerBalances(ISender sender, IAuditTrail audit)
    {
        var report = await sender.Send(new GetCustomerBalancesQuery());
        var rows = report.Items.Select(item => (IReadOnlyList<ReportCell>)
        [
            Text(item.Code),
            Text(item.Name),
            Number(item.Debit),
            Number(item.Credit),
            Number(item.Balance)
        ]).ToList();
        rows.Add([Text(""), Text("Toplam"), Number(report.Debit), Number(report.Credit), Number(report.Balance)]);
        await audit.RecordExportAsync("reports.customerBalances", "cari-bakiye.xlsx", report.Items.Count, "Excel");
        return File("Cari Bakiye", ["Cari kodu", "Ünvan", "Borç", "Alacak", "Bakiye"], rows, "cari-bakiye.xlsx");
    }

    public static async Task<Ok<CustomerExtractDto>> GetCustomerExtract(ISender sender, int customerId, DateOnly? from, DateOnly? to)
    {
        return TypedResults.Ok(await sender.Send(new GetCustomerExtractQuery { CustomerId = customerId, From = from, To = to }));
    }

    public static async Task<IResult> ExportCustomerExtract(ISender sender, IAuditTrail audit, int customerId, DateOnly? from, DateOnly? to)
    {
        var report = await sender.Send(new GetCustomerExtractQuery { CustomerId = customerId, From = from, To = to });
        var rows = report.Lines.Select(line => (IReadOnlyList<ReportCell>)
        [
            Text(line.TransactionDate.ToString("yyyy-MM-dd")),
            Text(line.DocumentNo),
            Text(line.EntryTitle),
            Number(line.Debit),
            Number(line.Credit),
            Number(line.Balance)
        ]).ToList();
        await audit.RecordExportAsync("reports.customerExtract", "cari-ekstre.xlsx", rows.Count, "Excel", Filters(("Müşteri", customerId.ToString(Invariant)), ("Başlangıç", Date(from)), ("Bitiş", Date(to))));
        return File("Cari Ekstre", ["Tarih", "Fiş", "Tür", "Borç", "Alacak", "Bakiye"], rows, "cari-ekstre.xlsx");
    }

    public static async Task<Ok<SupplierBalanceReportDto>> GetSupplierBalances(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetSupplierBalancesQuery()));
    }

    public static async Task<IResult> ExportSupplierBalances(ISender sender, IAuditTrail audit)
    {
        var report = await sender.Send(new GetSupplierBalancesQuery());
        var rows = report.Items.Select(item => (IReadOnlyList<ReportCell>)
        [
            Text(item.Code),
            Text(item.Name),
            Number(item.Debit),
            Number(item.Credit),
            Number(item.Balance)
        ]).ToList();
        rows.Add([Text(""), Text("Toplam"), Number(report.Debit), Number(report.Credit), Number(report.Balance)]);
        await audit.RecordExportAsync("reports.supplierBalances", "tedarikci-bakiye.xlsx", report.Items.Count, "Excel");
        return File("Tedarikçi Bakiye", ["Cari kodu", "Ünvan", "Borç", "Alacak", "Bakiye"], rows, "tedarikci-bakiye.xlsx");
    }

    public static async Task<Ok<SupplierExtractDto>> GetSupplierExtract(ISender sender, int supplierId, DateOnly? from, DateOnly? to)
    {
        return TypedResults.Ok(await sender.Send(new GetSupplierExtractQuery { SupplierId = supplierId, From = from, To = to }));
    }

    public static async Task<IResult> ExportSupplierExtract(ISender sender, IAuditTrail audit, int supplierId, DateOnly? from, DateOnly? to)
    {
        var report = await sender.Send(new GetSupplierExtractQuery { SupplierId = supplierId, From = from, To = to });
        var rows = report.Lines.Select(line => (IReadOnlyList<ReportCell>)
        [
            Text(line.TransactionDate.ToString("yyyy-MM-dd")),
            Text(line.DocumentNo),
            Text(line.EntryTitle),
            Number(line.Debit),
            Number(line.Credit),
            Number(line.Balance)
        ]).ToList();
        await audit.RecordExportAsync("reports.supplierExtract", "tedarikci-ekstre.xlsx", rows.Count, "Excel", Filters(("Tedarikçi", supplierId.ToString(Invariant)), ("Başlangıç", Date(from)), ("Bitiş", Date(to))));
        return File("Tedarikçi Ekstre", ["Tarih", "Fiş", "Tür", "Borç", "Alacak", "Bakiye"], rows, "tedarikci-ekstre.xlsx");
    }

    private static IResult File(string sheet, IReadOnlyList<string> headers, IReadOnlyList<IReadOnlyList<ReportCell>> rows, string fileName)
    {
        return Results.File(ReportSheet.Build(sheet, headers, rows), Excel, fileName);
    }

    private static readonly System.Globalization.CultureInfo Invariant = System.Globalization.CultureInfo.InvariantCulture;

    private static string? Date(DateOnly? value) => value?.ToString("yyyy-MM-dd", Invariant);

    /// <summary>Boş olmayan filtreleri işlem geçmişi için "Ad: değer" biçiminde birleştirir.</summary>
    private static string? Filters(params (string Name, string? Value)[] filters)
    {
        var parts = filters.Where(filter => !string.IsNullOrWhiteSpace(filter.Value)).Select(filter => $"{filter.Name}: {filter.Value}").ToList();
        return parts.Count == 0 ? null : string.Join(", ", parts);
    }

    private static ReportCell Text(string? value) => new(value, null);

    private static ReportCell Number(decimal value) => new(null, (double)value);
}
