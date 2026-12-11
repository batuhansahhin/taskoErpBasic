using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Constants;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Tasko.Infrastructure.Identity;

/// <summary>Personel hesapları için ASP.NET Identity işlemleri; kilit, panel girişini kapatır ve oturumları düşürür.</summary>
public class StaffAccountService : IStaffAccountService
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly TimeProvider _time;

    public StaffAccountService(UserManager<ApplicationUser> users, TimeProvider time)
    {
        _users = users;
        _time = time;
    }

    public async Task<IReadOnlyList<StaffAccount>> ListAsync(CancellationToken cancellationToken)
    {
        var list = new List<StaffAccount>();
        foreach (var user in await _users.Users.OrderBy(row => row.Email).ToListAsync(cancellationToken))
        {
            list.Add(await MapAsync(user));
        }

        return list;
    }

    public async Task<StaffAccount?> FindAsync(string userId) =>
        await _users.FindByIdAsync(userId) is { } user ? await MapAsync(user) : null;

    public async Task<string?> FindIdByEmailAsync(string email) => (await _users.FindByEmailAsync(email))?.Id;

    public async Task<(string? UserId, string? Error)> CreateAsync(string email, string temporaryPassword, IReadOnlyList<string> roles)
    {
        var user = new ApplicationUser { UserName = email, Email = email, MustChangePassword = true };
        var created = await _users.CreateAsync(user, temporaryPassword);
        if (!created.Succeeded)
        {
            return (null, ErrorText(created));
        }

        await _users.AddToRolesAsync(user, roles);
        return (user.Id, null);
    }

    public async Task<string?> SetEmailAsync(string userId, string email)
    {
        var user = await _users.FindByIdAsync(userId);
        if (user is null)
        {
            return "Personel bulunamadı.";
        }

        var token = await _users.GenerateChangeEmailTokenAsync(user, email);
        var changed = await _users.ChangeEmailAsync(user, email, token);
        if (!changed.Succeeded)
        {
            return ErrorText(changed);
        }

        var renamed = await _users.SetUserNameAsync(user, email);
        return renamed.Succeeded ? null : ErrorText(renamed);
    }

    public async Task SetRolesAsync(string userId, IReadOnlyList<string> roles)
    {
        var user = await _users.FindByIdAsync(userId) ?? throw new InvalidOperationException("Personel bulunamadı.");
        var current = await _users.GetRolesAsync(user);
        var remove = current.Where(Roles.All.Contains).Except(roles).ToList();
        var add = roles.Except(current).ToList();
        if (remove.Count > 0)
        {
            await _users.RemoveFromRolesAsync(user, remove);
        }

        if (add.Count > 0)
        {
            await _users.AddToRolesAsync(user, add);
        }

        if (remove.Count + add.Count > 0)
        {
            // Rol değişikliği açık oturumlarda bir sonraki doğrulamada geçerli olur.
            await _users.UpdateSecurityStampAsync(user);
        }
    }

    public async Task<string?> ResetPasswordAsync(string userId, string temporaryPassword)
    {
        var user = await _users.FindByIdAsync(userId);
        if (user is null)
        {
            return "Personel bulunamadı.";
        }

        var token = await _users.GeneratePasswordResetTokenAsync(user);
        var reset = await _users.ResetPasswordAsync(user, token, temporaryPassword);
        if (!reset.Succeeded)
        {
            return ErrorText(reset);
        }

        user.MustChangePassword = true;
        await _users.UpdateAsync(user);
        await _users.UpdateSecurityStampAsync(user);
        return null;
    }

    public async Task SetLockedAsync(string userId, bool locked)
    {
        var user = await _users.FindByIdAsync(userId) ?? throw new InvalidOperationException("Personel bulunamadı.");
        if (locked)
        {
            await _users.SetLockoutEnabledAsync(user, true);
            await _users.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
            await _users.UpdateSecurityStampAsync(user);
        }
        else
        {
            await _users.SetLockoutEndDateAsync(user, null);
            await _users.ResetAccessFailedCountAsync(user);
        }
    }

    public async Task<IReadOnlyList<string>> ActiveAdministratorIdsAsync()
    {
        var now = _time.GetUtcNow();
        return (await _users.GetUsersInRoleAsync(Roles.Administrator))
            .Where(user => user.LockoutEnd is null || user.LockoutEnd <= now)
            .Select(user => user.Id)
            .ToList();
    }

    private async Task<StaffAccount> MapAsync(ApplicationUser user) => new(
        user.Id,
        user.Email ?? user.UserName ?? string.Empty,
        (await _users.GetRolesAsync(user)).Where(Roles.All.Contains).OrderBy(role => role).ToList(),
        user.LockoutEnd is { } end && end > _time.GetUtcNow());

    private static string ErrorText(IdentityResult result) =>
        string.Join(" ", result.Errors.Select(error => error.Code switch
        {
            nameof(IdentityErrorDescriber.PasswordTooShort) => "Şifre çok kısa.",
            nameof(IdentityErrorDescriber.PasswordRequiresDigit) => "Şifre en az bir rakam içermeli.",
            nameof(IdentityErrorDescriber.PasswordRequiresLower) => "Şifre en az bir küçük harf içermeli.",
            nameof(IdentityErrorDescriber.PasswordRequiresUpper) => "Şifre en az bir büyük harf içermeli.",
            nameof(IdentityErrorDescriber.PasswordRequiresNonAlphanumeric) => "Şifre en az bir sembol içermeli (ör. !).",
            nameof(IdentityErrorDescriber.DuplicateUserName) or nameof(IdentityErrorDescriber.DuplicateEmail) => "Bu e-posta ile kayıtlı personel var.",
            nameof(IdentityErrorDescriber.InvalidEmail) or nameof(IdentityErrorDescriber.InvalidUserName) => "Geçerli bir e-posta girin.",
            _ => error.Description
        }).Distinct());
}
