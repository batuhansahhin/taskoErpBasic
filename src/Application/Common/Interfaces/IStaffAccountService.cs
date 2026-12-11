namespace Tasko.Application.Common.Interfaces;

/// <summary>Panel kimlik hesabının personel yönetimine açılan yüzü (vitrin müşterileri hariç).</summary>
public record StaffAccount(string Id, string Email, IReadOnlyList<string> Roles, bool IsLocked);

public interface IStaffAccountService
{
    Task<IReadOnlyList<StaffAccount>> ListAsync(CancellationToken cancellationToken);

    Task<StaffAccount?> FindAsync(string userId);

    Task<string?> FindIdByEmailAsync(string email);

    /// <summary>Hesabı geçici parolayla açar; ilk girişte parola değişimi zorunludur. Başarısızsa hata metni döner.</summary>
    Task<(string? UserId, string? Error)> CreateAsync(string email, string temporaryPassword, IReadOnlyList<string> roles);

    Task<string?> SetEmailAsync(string userId, string email);

    Task SetRolesAsync(string userId, IReadOnlyList<string> roles);

    /// <summary>Parolayı sıfırlar, ilk girişte değişimi zorunlu kılar ve açık oturumları düşürür.</summary>
    Task<string?> ResetPasswordAsync(string userId, string temporaryPassword);

    /// <summary>Kilitli hesap giriş yapamaz; kilitlemede açık oturumlar düşer.</summary>
    Task SetLockedAsync(string userId, bool locked);

    /// <summary>Kilitli olmayan Yönetici hesaplarının kimlikleri.</summary>
    Task<IReadOnlyList<string>> ActiveAdministratorIdsAsync();
}
