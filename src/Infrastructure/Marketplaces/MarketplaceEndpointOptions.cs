namespace Tasko.Infrastructure.Marketplaces;

public class MarketplaceEndpointOptions
{
    public const string SectionName = "MarketplaceEndpoints";

    public string TrendyolSandboxBaseUrl { get; set; } = string.Empty;

    public string HepsiburadaSandboxBaseUrl { get; set; } = string.Empty;

    public string CiceksepetiSandboxBaseUrl { get; set; } = string.Empty;
}

internal static class MarketplaceEndpoints
{
    public static string Or(string configured, string official)
        => string.IsNullOrWhiteSpace(configured) ? official : configured.TrimEnd('/');
}
