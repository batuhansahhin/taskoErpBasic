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
        groupBuilder.RequireAuthorization();
        groupBuilder.MapGet(Me, "me");
        groupBuilder.MapGet(ListUsers);
        groupBuilder.MapPut(SetRoles, "{userId}/roles");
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
            Roles = (await users.GetRolesAsync(current))
                .Where(role => Domain.Constants.Roles.All.Contains(role))
                .OrderBy(role => role)
                .ToList()
        });
    }

    public static async Task<Results<Ok<IReadOnlyList<StaffUserDto>>, ForbidHttpResult>> ListUsers(
        UserManager<ApplicationUser> users,
        ClaimsPrincipal principal)
    {
        if (!principal.IsInRole(Roles.Administrator))
        {
            return TypedResults.Forbid();
        }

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

    public static async Task<Results<NoContent, NotFound, BadRequest<string>, ForbidHttpResult>> SetRoles(
        UserManager<ApplicationUser> users,
        ClaimsPrincipal principal,
        string userId,
        SetStaffRolesRequest body)
    {
        if (!principal.IsInRole(Roles.Administrator))
        {
            return TypedResults.Forbid();
        }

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
