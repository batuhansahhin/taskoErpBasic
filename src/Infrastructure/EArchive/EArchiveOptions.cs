namespace Tasko.Infrastructure.EArchive;

public class EArchiveOptions
{
    /// <summary>
    /// Development-only escape hatch. When false (default), missing API key fails closed.
    /// </summary>
    public bool AllowDemoInvoiceNumbers { get; set; }

    public EArchiveAccount Trendyol { get; set; } = new() { BaseUrl = "https://apigw.trendyol.com" };

    public EArchiveAccount Qnb { get; set; } = new() { BaseUrl = "https://earsiv.qnbesolutions.com.tr" };

    public EArchiveAccount Parasut { get; set; } = new() { BaseUrl = "https://api.parasut.com" };
}

public class EArchiveAccount
{
    public string BaseUrl { get; set; } = string.Empty;

    public string ApiKey { get; set; } = string.Empty;

    public string ApiSecret { get; set; } = string.Empty;

    public string CompanyOrSupplierId { get; set; } = string.Empty;
}
