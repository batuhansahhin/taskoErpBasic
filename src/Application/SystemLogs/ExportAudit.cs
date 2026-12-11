using System.Globalization;
using Tasko.Application.Auditing;
using Tasko.Application.Common.Logging;
using Tasko.Domain.Entities;

namespace Tasko.Application.SystemLogs;

/// <summary>Veri içeren dışa aktarımları (tarayıcı CSV veya sunucu Excel) işlem geçmişine tek biçimde yazar.</summary>
public static class ExportAudit
{
    public static Task RecordExportAsync(
        this IAuditTrail audit,
        string screen,
        string label,
        int rowCount,
        string? scope = null,
        string? filters = null)
    {
        var changes = new List<AuditChange>
        {
            new("Screen", "Ekran", null, screen),
            new("RowCount", "Satır", null, rowCount.ToString(CultureInfo.InvariantCulture))
        };
        if (!string.IsNullOrWhiteSpace(scope))
        {
            changes.Add(new AuditChange("Scope", "Kapsam", null, scope));
        }

        if (!string.IsNullOrWhiteSpace(filters))
        {
            changes.Add(new AuditChange("Filters", "Filtreler", null, filters));
        }

        return audit.RecordAsync(AuditActions.Export, "export", "Export", null, label, changes);
    }
}
