using System.Security.Claims;
using Tasko.Application.Staff;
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
        groupBuilder.MapGet(ListStaff).RequireAuthorization(nameof(RoleSets.Admin));
        groupBuilder.MapPost(CreateStaff).RequireAuthorization(nameof(RoleSets.Admin));
        groupBuilder.MapPut(UpdateStaff, "{userId}").RequireAuthorization(nameof(RoleSets.Admin));
        groupBuilder.MapPost(SetPassword, "{userId}/password").RequireAuthorization(nameof(RoleSets.Admin));
        groupBuilder.MapDelete(DeleteStaff, "{userId}").RequireAuthorization(nameof(RoleSets.Admin));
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

    public static async Task<Ok<IReadOnlyList<StaffMemberDto>>> ListStaff(ISender sender) =>
        TypedResults.Ok(await sender.Send(new ListStaffQuery()));

    /// <summary>Yeni personel; sistem tek kullanımlık ilk giriş kodu üretir ve yalnız bu yanıtta döner.</summary>
    public static async Task<Created<CreatedStaffDto>> CreateStaff(ISender sender, CreateStaffCommand command)
    {
        var created = await sender.Send(command);
        return TypedResults.Created($"/api/Staff/{created.Member.Id}", created);
    }

    public static async Task<Ok<StaffMemberDto>> UpdateStaff(ISender sender, string userId, UpdateStaffCommand command) =>
        TypedResults.Ok(await sender.Send(command with { Id = userId }));

    /// <summary>Yönetici personele şifre belirler; personel bir sonraki girişte değiştirmek zorundadır.</summary>
    public static async Task<NoContent> SetPassword(ISender sender, string userId, SetStaffPasswordRequest body)
    {
        await sender.Send(new SetStaffPasswordCommand(userId, body.Password ?? string.Empty));
        return TypedResults.NoContent();
    }

    public static async Task<NoContent> DeleteStaff(ISender sender, string userId)
    {
        await sender.Send(new DeleteStaffCommand(userId));
        return TypedResults.NoContent();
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
}

public class StaffMeDto
{
    public string Email { get; init; } = string.Empty;

    public bool MustChangePassword { get; init; }

    public IReadOnlyList<string> Roles { get; init; } = [];
}

public class ChangeOwnPasswordRequest
{
    public string? CurrentPassword { get; init; }

    public string? NewPassword { get; init; }
}

public class SetStaffPasswordRequest
{
    public string? Password { get; init; }
}
