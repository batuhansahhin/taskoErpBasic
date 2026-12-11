namespace Tasko.Domain.Entities;

/// <summary>
/// Panel personelinin kişisel ve iş bilgileri; kimlik hesabına (<see cref="UserId"/>) bire bir bağlıdır.
/// Silinen personel kalıcı silinmez: hesabı kilitlenir, profil gizlenir, geçmiş kayıtlarda adı görünür.
/// </summary>
public class StaffProfile : BaseAuditableEntity
{
    public const int UserIdMaxLength = 450;
    public const int NameMaxLength = 100;
    public const int PhoneMaxLength = 20;
    public const int TitleMaxLength = 128;
    public const int AddressMaxLength = 512;
    public const int BloodTypeMaxLength = 16;
    public const int ContactNameMaxLength = 128;

    public string UserId { get; set; } = string.Empty;

    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    /// <summary>Yalnız rakam (ör. 05321234567).</summary>
    public string? Phone { get; set; }

    public string? Title { get; set; }

    public string? Address { get; set; }

    public string? BloodType { get; set; }

    public string? EmergencyContactName { get; set; }

    public string? EmergencyContactPhone { get; set; }

    public DateOnly? StartDate { get; set; }

    public DateOnly? EndDate { get; set; }

    public bool IsActive { get; set; } = true;

    public bool IsDeleted { get; set; }
}

public static class BloodTypes
{
    public static readonly IReadOnlyList<string> All =
        ["A Rh (+)", "A Rh (-)", "B Rh (+)", "B Rh (-)", "AB Rh (+)", "AB Rh (-)", "0 Rh (+)", "0 Rh (-)"];
}
