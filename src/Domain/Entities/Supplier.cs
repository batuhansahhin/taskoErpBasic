namespace Tasko.Domain.Entities;

public class Supplier : PartyCard
{
    public const string DefaultAccountCategory = "320.01";

    public Supplier()
    {
        AccountCategory = DefaultAccountCategory;
    }
}
