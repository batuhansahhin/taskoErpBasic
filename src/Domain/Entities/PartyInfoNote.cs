namespace Tasko.Domain.Entities;

/// <summary>Cari kartta bilgi/arama notu kaydı.</summary>
public class PartyInfoNote
{
    public string Reason { get; set; } = string.Empty;

    public DateOnly NoteDate { get; set; }

    public string? StaffName { get; set; }

    public bool Alert { get; set; }

    public bool IsActive { get; set; } = true;

    public string? Content { get; set; }
}
