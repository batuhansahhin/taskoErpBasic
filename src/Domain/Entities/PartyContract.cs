namespace Tasko.Domain.Entities;

/// <summary>Cari kartta sözleşme kaydı (TL).</summary>
public class PartyContract
{
    public string ContractNo { get; set; } = string.Empty;

    public DateOnly StartDate { get; set; }

    public DateOnly? EndDate { get; set; }

    public decimal Amount { get; set; }
}
