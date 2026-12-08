using System.Data;
using System.Data.Common;
using Tasko.Application.Sales.Storefront.Commands.PreviewB2CIntegrationQuery;
using Microsoft.EntityFrameworkCore;

namespace Tasko.Infrastructure.Data;

public sealed class B2CSqlPreviewRunner : IB2CSqlPreviewRunner
{
    private readonly ApplicationDbContext _context;

    public B2CSqlPreviewRunner(ApplicationDbContext context) => _context = context;

    public async Task<B2CIntegrationQueryPreviewDto> RunSelectAsync(string sql, CancellationToken cancellationToken)
    {
        PreviewB2CIntegrationQueryCommandHandler.ValidateSelectOnly(
            PreviewB2CIntegrationQueryCommandHandler.Normalize(sql));

        var limited = $"SELECT * FROM ({sql}) AS q LIMIT 100";
        if (_context.Database.IsSqlServer())
        {
            limited = $"SELECT TOP 100 * FROM ({sql}) AS q";
        }

        await _context.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await using var command = _context.Database.GetDbConnection().CreateCommand();
            command.CommandText = limited;
            command.CommandType = CommandType.Text;
            command.CommandTimeout = 15;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            var columns = Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToList();
            var rows = new List<IReadOnlyList<object?>>();
            while (await reader.ReadAsync(cancellationToken))
            {
                var row = new object?[reader.FieldCount];
                for (var i = 0; i < reader.FieldCount; i++)
                {
                    row[i] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                }

                rows.Add(row);
            }

            return new B2CIntegrationQueryPreviewDto
            {
                Columns = columns,
                Rows = rows,
                RowCount = rows.Count
            };
        }
        finally
        {
            await _context.Database.CloseConnectionAsync();
        }
    }
}
