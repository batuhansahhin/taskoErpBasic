namespace Tasko.Domain.Entities;

public class CashClose : BaseAuditableEntity
{
    public int CompanyId { get; set; }

    public DateOnly BusinessDate { get; set; }

    public decimal PosCash { get; set; }

    public decimal CollectionCash { get; set; }

    public decimal CardTotal { get; set; }

    public decimal CountedCash { get; set; }

    public decimal Difference { get; set; }
}
