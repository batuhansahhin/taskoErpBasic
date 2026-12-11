using Tasko.Application.Common.Logging;
using Tasko.Domain.Entities;
using Tasko.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Tasko.Web.Endpoints;

public class Users : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        // Sprint 7.10: panelde açık kayıt yok; personeli Yönetici /api/Staff üzerinden ekler.
        groupBuilder.MapIdentityApi<ApplicationUser>()
            .AddEndpointFilter(async (context, next) =>
                context.HttpContext.Request.Path.Value?.EndsWith("/register", StringComparison.OrdinalIgnoreCase) == true
                    ? Results.NotFound()
                    : await next(context))
            .AddEndpointFilter(AuditLoginAsync);

        groupBuilder.MapPost(Logout, "logout").RequireAuthorization(AuthorizationPolicies.Authenticated);
    }

    [EndpointSummary("Log out")]
    [EndpointDescription("Logs out the current user by clearing the authentication cookie.")]
    public static async Task<Results<Ok, UnauthorizedHttpResult>> Logout(SignInManager<ApplicationUser> signInManager, IAuditTrail audit, [FromBody] object empty)
    {
        if (empty != null)
        {
            await audit.RecordAsync(AuditActions.Logout, "auth", "Session", null, "Panel oturumu");
            await signInManager.SignOutAsync();
            return TypedResults.Ok();
        }

        return TypedResults.Unauthorized();
    }

    /// <summary>
    /// Panel girişini işlem geçmişine yazar: başarılı giriş kullanıcıyla, başarısız giriş yalnız yazılan e-posta ve
    /// nedenle. Şifre hiçbir zaman yazılmaz.
    /// </summary>
    private static async ValueTask<object?> AuditLoginAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var result = await next(context);
        var http = context.HttpContext;
        if (!http.Request.Path.Value?.EndsWith("/login", StringComparison.OrdinalIgnoreCase) ?? true)
        {
            return result;
        }

        var email = context.Arguments.OfType<LoginRequest>().FirstOrDefault()?.Email?.Trim();
        var audit = http.RequestServices.GetRequiredService<IAuditTrail>();
        // Identity girişi Results<Ok, Empty, Problem> sarmalayıcısı döner; asıl sonuç içindedir.
        var outcome = result is INestedHttpResult nested ? nested.Result : result;
        if (outcome is ProblemHttpResult problem)
        {
            var reason = problem.ProblemDetails.Detail switch
            {
                "LockedOut" => "Hesap pasif veya kilitli.",
                "NotAllowed" => "Giriş izni yok.",
                _ => "Geçersiz e-posta veya şifre."
            };
            await audit.RecordAsync(AuditActions.LoginFailed, "auth", "Session", null, email,
                [new AuditChange("Reason", "Neden", null, reason)], actorName: email);
            return result;
        }

        var user = string.IsNullOrEmpty(email) ? null : await http.RequestServices.GetRequiredService<UserManager<ApplicationUser>>().FindByEmailAsync(email);
        await audit.RecordAsync(AuditActions.Login, "auth", "Session", null, "Panel oturumu", actorId: user?.Id, actorName: user?.Email ?? email);
        return result;
    }
}
