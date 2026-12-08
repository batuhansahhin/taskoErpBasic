namespace Tasko.Domain.Constants;

public abstract class Roles
{
    public const string Administrator = nameof(Administrator);

    public const string StockClerk = nameof(StockClerk);

    public const string Finance = nameof(Finance);

    public const string B2CManager = nameof(B2CManager);

    public static readonly string[] All =
    [
        Administrator,
        StockClerk,
        Finance,
        B2CManager
    ];
}
