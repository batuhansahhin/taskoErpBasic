using System.Text.RegularExpressions;
using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.Storefront.Commands.PreviewB2CIntegrationQuery;

[Authorize(Roles = RoleSets.Channels)]
public record PreviewB2CIntegrationQueryCommand(string Sql) : IRequest<B2CIntegrationQueryPreviewDto>;

public class B2CIntegrationQueryPreviewDto
{
    public IReadOnlyList<string> Columns { get; init; } = [];

    public IReadOnlyList<IReadOnlyList<object?>> Rows { get; init; } = [];

    public int RowCount { get; init; }
}

public interface IB2CSqlPreviewRunner
{
    Task<B2CIntegrationQueryPreviewDto> RunSelectAsync(string sql, CancellationToken cancellationToken);
}

public partial class PreviewB2CIntegrationQueryCommandHandler
    : IRequestHandler<PreviewB2CIntegrationQueryCommand, B2CIntegrationQueryPreviewDto>
{
    private static readonly string[] AllowedTables =
    [
        "B2CProductListings",
        "B2CCategorySettings",
        "B2CIntegrationConfigs",
        "B2CIntegrationLogs"
    ];

    private readonly IB2CSqlPreviewRunner _runner;
    private readonly IApplicationDbContext _context;

    public PreviewB2CIntegrationQueryCommandHandler(IB2CSqlPreviewRunner runner, IApplicationDbContext context)
    {
        _runner = runner;
        _context = context;
    }

    public async Task<B2CIntegrationQueryPreviewDto> Handle(
        PreviewB2CIntegrationQueryCommand request,
        CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var sql = Normalize(request.Sql);
        ValidateSelectOnly(sql);

        try
        {
            var result = await _runner.RunSelectAsync(sql, cancellationToken);
            await B2CIsolatedStore.WriteLogAsync(
                _context, companyId, B2CIsolatedStore.SourcePanel, "QueryPreview", result.RowCount, true,
                sql.Length > 400 ? sql[..400] : sql, cancellationToken);
            return result;
        }
        catch (ValidationException)
        {
            throw;
        }
        catch (Exception ex)
        {
            await B2CIsolatedStore.WriteLogAsync(
                _context, companyId, B2CIsolatedStore.SourcePanel, "QueryPreview", 0, false,
                ex.Message, cancellationToken);
            throw new ValidationException([new ValidationFailure("sql", $"Sorgu çalıştırılamadı: {ex.Message}")]);
        }
    }

    public static string Normalize(string? sql)
    {
        var text = (sql ?? string.Empty).Trim();
        text = BlockCommentRegex().Replace(text, " ");
        text = LineCommentRegex().Replace(text, " ");
        return WhitespaceRegex().Replace(text, " ").Trim().TrimEnd(';').Trim();
    }

    public static void ValidateSelectOnly(string sql)
    {
        if (string.IsNullOrWhiteSpace(sql))
        {
            throw new ValidationException([new ValidationFailure("sql", "SQL boş olamaz.")]);
        }

        if (!sql.StartsWith("SELECT", StringComparison.OrdinalIgnoreCase))
        {
            throw new ValidationException([new ValidationFailure("sql", "Yalnızca SELECT ile başlayan sorgulara izin verilir.")]);
        }

        if (sql.Contains(';'))
        {
            throw new ValidationException([new ValidationFailure("sql", "Çoklu ifade / noktalı virgül yasaktır.")]);
        }

        if (ForbiddenKeywordRegex().IsMatch(sql))
        {
            throw new ValidationException([new ValidationFailure("sql", "INSERT/UPDATE/DELETE/DROP ve benzeri ifadeler engellendi.")]);
        }

        var tables = FromTableRegex().Matches(sql)
            .Select(match => match.Groups[1].Value)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (tables.Count == 0)
        {
            throw new ValidationException([new ValidationFailure("sql", "Sorguda izin verilen B2C tablolarından biri bulunamadı.")]);
        }

        foreach (var table in tables)
        {
            if (!AllowedTables.Contains(table, StringComparer.OrdinalIgnoreCase))
            {
                throw new ValidationException([new ValidationFailure("sql", $"Tablo izni yok: {table}. Yalnızca izole B2C tabloları.")]);
            }
        }
    }

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex BlockCommentRegex();

    [GeneratedRegex(@"--.*?$", RegexOptions.Multiline)]
    private static partial Regex LineCommentRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    [GeneratedRegex(
        @"\b(INSERT|UPDATE|DELETE|DROP|ALTER|TRUNCATE|EXEC|EXECUTE|MERGE|CREATE|GRANT|REVOKE|INTO|OPENROWSET|OPENDATASOURCE|XP_)\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex ForbiddenKeywordRegex();

    [GeneratedRegex(@"\b(?:FROM|JOIN)\s+([A-Za-z_][A-Za-z0-9_]*)", RegexOptions.IgnoreCase)]
    private static partial Regex FromTableRegex();
}
