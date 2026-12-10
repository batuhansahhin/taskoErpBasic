using System.Security.Claims;
using Tasko.Domain.Constants;
using Tasko.Infrastructure.Identity;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;

namespace Tasko.Web.Endpoints;

public class Staff : IEndpointGroup
{
    public static string? RoutePrefix => "/api/Staff";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(AuthorizationPolicies.Authenticated);
        groupBuilder.MapGet(Me, "me");
        groupBuilder.MapPost(ChangeOwnPassword, "me/password");
        groupBuilder.MapGet(ListUsers).RequireAuthorization(nameof(RoleSets.Admin));
        groupBuilder.MapPost(CreateUser).RequireAuthorization(nameof(RoleSets.Admin));
        groupBuilder.MapPut(SetRoles, "{userId}/roles").RequireAuthorization(nameof(RoleSets.Admin));
        groupBuilder.MapPost(ResetPassword, "{userId}/password").RequireAuthorization(nameof(RoleSets.Admin));
    }

    public static async Task<Ok<StaffMeDto>> Me(UserManager<ApplicationUser> users, ClaimsPrincipal principal)
    {
        var current = await users.GetUserAsync(principal);
        if (current is null)
        {
            return TypedResults.Ok(new StaffMeDto());
        }

        return TypedResults.Ok(new StaffMeDto
        {
            Email = current.Email ?? current.UserName ?? string.Empty,
            MustChangePassword = current.MustChangePassword,
            Roles = (await users.GetRolesAsync(current))
                .Where(role => Domain.Constants.Roles.All.Contains(role))
                .OrderBy(role => role)
                .ToList()
        });
    }

    public static async Task<Ok<IReadOnlyList<StaffUserDto>>> ListUsers(
        UserManager<ApplicationUser> users)
    {
        var list = new List<StaffUserDto>();
        foreach (var item in users.Users.OrderBy(row => row.Email).ToList())
        {
            list.Add(new StaffUserDto
            {
                Id = item.Id,
                Email = item.Email ?? item.UserName ?? string.Empty,
                Roles = (await users.GetRolesAsync(item))
                    .Where(role => Domain.Constants.Roles.All.Contains(role))
                    .OrderBy(role => role)
                    .ToList()
            });
        }

        return TypedResults.Ok<IReadOnlyList<StaffUserDto>>(list);
    }

    /// <summary>Sprint 7.10: personeli yalnız Yönetici ekler; geçici parola ilk girişte değiştirilir.</summary>
    public static async Task<Results<Created<StaffUserDto>, BadRequest<string>>> CreateUser(
        UserManager<ApplicationUser> users,
        CreateStaffUserRequest body)
    {
        var email = (body.Email ?? string.Empty).Trim();
        if (email.Length == 0 || !email.Contains('@'))
        {
            return TypedResults.BadRequest("Geçerli bir e-posta girin.");
        }

        var roles = (body.Roles ?? []).Distinct(StringComparer.Ordinal).ToList();
        if (roles.Count == 0)
        {
            return TypedResults.BadRequest("En az bir rol seçin.");
        }

        if (roles.Any(role => !Roles.All.Contains(role)))
        {
            return TypedResults.BadRequest("Geçersiz rol.");
        }

        if (await users.FindByEmailAsync(email) is not null)
        {
            return TypedResults.BadRequest("Bu e-posta ile kayıtlı personel var.");
        }

        var user = new ApplicationUser { UserName = email, Email = email, MustChangePassword = true };
        var created = await users.CreateAsync(user, body.TemporaryPassword ?? string.Empty);
        if (!created.Succeeded)
        {
            return TypedResults.BadRequest(IdentityErrorText(created));
        }

        await users.AddToRolesAsync(user, roles);
        var dto = new StaffUserDto { Id = user.Id, Email = email, Roles = roles.OrderBy(role => role).ToList() };
        return TypedResults.Created($"/api/Staff/{user.Id}", dto);
    }

    /// <summary>Sprint 7.11: giriş yapan personel kendi parolasını değiştirir; zorunlu değişim bayrağı kalkar.</summary>
    public static async Task<Results<NoContent, UnauthorizedHttpResult, BadRequest<string>>> ChangeOwnPassword(
        UserManager<ApplicationUser> users,
        SignInManager<ApplicationUser> signIn,
        ClaimsPrincipal principal,
        ChangeOwnPasswordRequest body)
    {
        var user = await users.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        if (string.Equals(body.CurrentPassword, body.NewPassword, StringComparison.Ordinal))
        {
            return TypedResults.BadRequest("Yeni parola mevcut paroladan farklı olmalı.");
        }

        var changed = await users.ChangePasswordAsync(user, body.CurrentPassword ?? string.Empty, body.NewPassword ?? string.Empty);
        if (!changed.Succeeded)
        {
            return TypedResults.BadRequest(IdentityErrorText(changed));
        }

        user.MustChangePassword = false;
        await users.UpdateAsync(user);
        await signIn.RefreshSignInAsync(user);
        return TypedResults.NoContent();
    }

    /// <summary>
    /// Şifremi unuttum: Yönetici personele geçici parola verir; personel ilk girişte değiştirir.
    /// Güvenlik damgası yenilenir, açık oturumlar düşer.
    /// </summary>
    public static async Task<Results<NoContent, NotFound, BadRequest<string>>> ResetPassword(
        UserManager<ApplicationUser> users,
        ClaimsPrincipal principal,
        string userId,
        ResetStaffPasswordRequest body)
    {
        var user = await users.FindByIdAsync(userId);
        if (user is null)
        {
            return TypedResults.NotFound();
        }

        if (string.Equals(users.GetUserId(principal), user.Id, StringComparison.Ordinal))
        {
            return TypedResults.BadRequest("Kendi parolanızı parola değiştirme ekranından değiştirin.");
        }

        var token = await users.GeneratePasswordResetTokenAsync(user);
        var reset = await users.ResetPasswordAsync(user, token, body.TemporaryPassword ?? string.Empty);
        if (!reset.Succeeded)
        {
            return TypedResults.BadRequest(IdentityErrorText(reset));
        }

        user.MustChangePassword = true;
        await users.UpdateAsync(user);
        await users.UpdateSecurityStampAsync(user);
        return TypedResults.NoContent();
    }

    private static string IdentityErrorText(IdentityResult result) =>
        string.Join(" ", result.Errors.Select(error => error.Code switch
        {
            nameof(IdentityErrorDescriber.PasswordMismatch) => "Mevcut parola hatalı.",
            nameof(IdentityErrorDescriber.PasswordTooShort) => "Parola en az 6 karakter olmalı.",
            nameof(IdentityErrorDescriber.PasswordRequiresDigit) => "Parola en az bir rakam içermeli.",
            nameof(IdentityErrorDescriber.PasswordRequiresLower) => "Parola en az bir küçük harf içermeli.",
            nameof(IdentityErrorDescriber.PasswordRequiresUpper) => "Parola en az bir büyük harf içermeli.",
            nameof(IdentityErrorDescriber.PasswordRequiresNonAlphanumeric) => "Parola en az bir sembol içermeli (ör. !).",
            nameof(IdentityErrorDescriber.PasswordRequiresUniqueChars) => "Parola daha fazla farklı karakter içermeli.",
            nameof(IdentityErrorDescriber.DuplicateUserName) or nameof(IdentityErrorDescriber.DuplicateEmail) => "Bu e-posta ile kayıtlı personel var.",
            nameof(IdentityErrorDescriber.InvalidEmail) => "Geçerli bir e-posta girin.",
            _ => error.Description
        }).Distinct());

    public static async Task<Results<NoContent, NotFound, BadRequest<string>>> SetRoles(
        UserManager<ApplicationUser> users,
        string userId,
        SetStaffRolesRequest body)
    {
        var user = await users.FindByIdAsync(userId);
        if (user is null)
        {
            return TypedResults.NotFound();
        }

        var wanted = (body.Roles ?? [])
            .Where(role => Roles.All.Contains(role))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if ((body.Roles ?? []).Any(role => !Roles.All.Contains(role)))
        {
            return TypedResults.BadRequest("Geçersiz rol.");
        }

        var current = await users.GetRolesAsync(user);
        var remove = current.Except(wanted).ToList();
        var add = wanted.Except(current).ToList();
        if (remove.Count > 0)
        {
            await users.RemoveFromRolesAsync(user, remove);
        }

        if (add.Count > 0)
        {
            await users.AddToRolesAsync(user, add);
        }

        return TypedResults.NoContent();
    }
}

public class StaffMeDto
{
    public string Email { get; init; } = string.Empty;

    public bool MustChangePassword { get; init; }

    public IReadOnlyList<string> Roles { get; init; } = [];
}

public class StaffUserDto
{
    public string Id { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    public IReadOnlyList<string> Roles { get; init; } = [];
}

public class SetStaffRolesRequest
{
    public List<string> Roles { get; init; } = [];
}

public class CreateStaffUserRequest
{
    public string? Email { get; init; }

    public string? TemporaryPassword { get; init; }

    public List<string> Roles { get; init; } = [];
}

public class ChangeOwnPasswordRequest
{
    public string? CurrentPassword { get; init; }

    public string? NewPassword { get; init; }
}

public class ResetStaffPasswordRequest
{
    public string? TemporaryPassword { get; init; }
}
