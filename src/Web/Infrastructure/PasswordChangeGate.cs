using Tasko.Infrastructure.Identity;

namespace Tasko.Web.Infrastructure;

/// <summary>
/// Sprint 7.11: geçici/varsayılan parolalı panel kullanıcısı parolasını değiştirene kadar
/// yalnız kimlik, çıkış ve parola değişimi uçlarını çağırabilir.
/// </summary>
public static class PasswordChangeGate
{
    private static readonly string[] OpenPaths =
    [
        "/api/Users/login",
        "/api/Users/logout",
        "/api/Staff/me",
        "/api/storefront"
    ];

    public static IApplicationBuilder UsePasswordChangeGate(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var path = context.Request.Path;
            if (path.StartsWithSegments("/api")
                && context.User.HasClaim(TaskoUserClaimsPrincipalFactory.MustChangePasswordClaim, "true")
                && !OpenPaths.Any(open => path.StartsWithSegments(open, StringComparison.OrdinalIgnoreCase)))
            {
                await Results.Problem(
                    title: "Parolanızı değiştirmeniz gerekiyor.",
                    statusCode: StatusCodes.Status403Forbidden).ExecuteAsync(context);
                return;
            }

            await next(context);
        });
}
