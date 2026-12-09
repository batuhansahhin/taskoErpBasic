namespace Tasko.Domain.Entities;

/// <summary>Cari kartta yetkili kişi.</summary>
public class PartyContactPerson
{
    public string FullName { get; set; } = string.Empty;

    public string? Department { get; set; }

    public string? Role { get; set; }

    public string? Phone { get; set; }

    public string? MobilePhone { get; set; }

    public string? Email { get; set; }

    public bool IsActive { get; set; } = true;
}
