using Tasko.Application.Common.Interfaces;

namespace Tasko.Application.Common;

/// <summary>
/// Kurulum (veritabanı) başına tek firma kuralı (Sprint 2.6). Tüm firma kapsamlı sorgular bu id ile filtrelenir.
/// Veritabanında ikinci firma bulunursa işlem açık bir hatayla durur; sessizce yanlış firmaya yazılmaz.
/// </summary>
public static class CompanyScope
{
    public const string SingleCompanyViolation =
        "Tasko kurulum başına tek firma destekler; veritabanında birden fazla firma kaydı var.";

    public static async Task<int> RequireIdAsync(IApplicationDbContext context, CancellationToken cancellationToken)
    {
        var ids = await context.Companies
            .AsNoTracking()
            .OrderBy(company => company.Id)
            .Select(company => company.Id)
            .Take(2)
            .ToListAsync(cancellationToken);

        return ids.Count switch
        {
            0 => throw new NotFoundException("default", "Company"),
            1 => ids[0],
            _ => throw new InvalidOperationException(SingleCompanyViolation),
        };
    }
}
