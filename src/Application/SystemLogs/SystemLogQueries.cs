using Tasko.Application.Auditing;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Logging;
using Tasko.Application.Common.Security;
using Tasko.Domain.Entities;

namespace Tasko.Application.SystemLogs;

/// <summary>Tarih filtresi Türkiye günü (UTC+3) sınırlarıyla hesaplanır.</summary>
internal static class TurkeyDay
{
    private static readonly TimeSpan Offset = TimeSpan.FromHours(3);

    public static DateTimeOffset Start(DateOnly date) => new(date.ToDateTime(TimeOnly.MinValue), Offset);
}

public class SystemLogItemDto
{
    public long Id { get; init; }

    public string Level { get; init; } = string.Empty;

    public string Message { get; init; } = string.Empty;

    public string? Exception { get; init; }

    public DateTimeOffset CreatedAt { get; init; }

    public string? UserId { get; init; }

    public string? UserName { get; init; }

    public string? RequestPath { get; init; }

    public int? StatusCode { get; init; }

    public string? Source { get; init; }
}

public class SystemLogPageDto
{
    public IReadOnlyList<SystemLogItemDto> Items { get; init; } = [];

    public int TotalCount { get; init; }

    public int Page { get; init; }

    public int PageSize { get; init; }

    /// <summary>Filtre seçenekleri: seçili seviyedeki kaynaklar ve durum kodları.</summary>
    public IReadOnlyList<string> Sources { get; init; } = [];

    public IReadOnlyList<int> StatusCodes { get; init; } = [];
}

[Authorize(Roles = RoleSets.Admin)]
public record GetSystemLogsQuery : IRequest<SystemLogPageDto>
{
    public string? Level { get; init; }

    public string? Search { get; init; }

    public string? UserId { get; init; }

    public int? StatusCode { get; init; }

    public string? Source { get; init; }

    public DateOnly? DateFrom { get; init; }

    public DateOnly? DateTo { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 25;
}

public class GetSystemLogsQueryValidator : AbstractValidator<GetSystemLogsQuery>
{
    public GetSystemLogsQueryValidator()
    {
        RuleFor(query => query.Level).Must(level => level is null or SystemLogLevels.Error or SystemLogLevels.Warning)
            .WithMessage("Seviye Error veya Warning olmalı.");
        RuleFor(query => query.Page).GreaterThan(0);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 200);
        RuleFor(query => query).Must(query => query.DateFrom is null || query.DateTo is null || query.DateFrom <= query.DateTo)
            .WithMessage("Başlangıç tarihi bitişten sonra olamaz.");
    }
}

public class GetSystemLogsQueryHandler : IRequestHandler<GetSystemLogsQuery, SystemLogPageDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IIdentityService _identity;

    public GetSystemLogsQueryHandler(IApplicationDbContext context, IIdentityService identity)
    {
        _context = context;
        _identity = identity;
    }

    public async Task<SystemLogPageDto> Handle(GetSystemLogsQuery request, CancellationToken cancellationToken)
    {
        var scoped = _context.SystemLogs.AsNoTracking();
        if (request.Level is not null)
        {
            scoped = scoped.Where(log => log.Level == request.Level);
        }

        var sources = await scoped.Where(log => log.Source != null).Select(log => log.Source!).Distinct().OrderBy(source => source).ToListAsync(cancellationToken);
        var statusCodes = await scoped.Where(log => log.StatusCode != null).Select(log => log.StatusCode!.Value).Distinct().OrderBy(code => code).ToListAsync(cancellationToken);

        var query = scoped;
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(log => log.Message.Contains(term) || (log.RequestPath != null && log.RequestPath.Contains(term))
                || (log.Source != null && log.Source.Contains(term)) || (log.Exception != null && log.Exception.Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(request.UserId))
        {
            query = query.Where(log => log.UserId == request.UserId);
        }

        if (request.StatusCode is int status)
        {
            query = query.Where(log => log.StatusCode == status);
        }

        if (!string.IsNullOrWhiteSpace(request.Source))
        {
            query = query.Where(log => log.Source == request.Source);
        }

        if (request.DateFrom is DateOnly from)
        {
            var start = TurkeyDay.Start(from);
            query = query.Where(log => log.CreatedAt >= start);
        }

        if (request.DateTo is DateOnly to)
        {
            var end = TurkeyDay.Start(to.AddDays(1));
            query = query.Where(log => log.CreatedAt < end);
        }

        var total = await query.CountAsync(cancellationToken);
        var logs = await query.OrderByDescending(log => log.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);
        var names = await UserNames.ResolveAsync(_identity, logs.Select(log => log.UserId));

        return new SystemLogPageDto
        {
            Items = logs.Select(log => new SystemLogItemDto
            {
                Id = log.Id,
                Level = log.Level,
                Message = log.Message,
                Exception = log.Exception,
                CreatedAt = log.CreatedAt,
                UserId = log.UserId,
                UserName = log.UserId is null ? null : names.GetValueOrDefault(log.UserId),
                RequestPath = log.RequestPath,
                StatusCode = log.StatusCode,
                Source = log.Source
            }).ToList(),
            TotalCount = total,
            Page = request.Page,
            PageSize = request.PageSize,
            Sources = sources,
            StatusCodes = statusCodes
        };
    }
}

internal static class UserNames
{
    public static async Task<Dictionary<string, string>> ResolveAsync(IIdentityService identity, IEnumerable<string?> ids)
    {
        var names = new Dictionary<string, string>();
        foreach (var id in ids.OfType<string>().Distinct())
        {
            names[id] = await identity.GetUserNameAsync(id) ?? id;
        }

        return names;
    }
}

public class AuditOperationDto
{
    public string CorrelationId { get; init; } = string.Empty;

    public DateTimeOffset CreatedAt { get; init; }

    public string? ActorId { get; init; }

    public string ActorName { get; init; } = AuditCatalog.SystemActor;

    /// <summary>Tek eylem veya <c>mixed</c>.</summary>
    public string Action { get; init; } = string.Empty;

    public IReadOnlyList<string> Modules { get; init; } = [];

    public string Summary { get; init; } = string.Empty;

    public int EntryCount { get; init; }

    public string? IpAddress { get; init; }

    public string? RequestPath { get; init; }
}

public class AuditOperationPageDto
{
    public IReadOnlyList<AuditOperationDto> Items { get; init; } = [];

    public int TotalCount { get; init; }

    public int Page { get; init; }

    public int PageSize { get; init; }
}

[Authorize(Roles = RoleSets.Admin)]
public record ListAuditOperationsQuery : IRequest<AuditOperationPageDto>
{
    public string? Search { get; init; }

    public string? UserId { get; init; }

    public string? Module { get; init; }

    public string? Action { get; init; }

    public DateOnly? DateFrom { get; init; }

    public DateOnly? DateTo { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 25;
}

public class ListAuditOperationsQueryValidator : AbstractValidator<ListAuditOperationsQuery>
{
    public ListAuditOperationsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThan(0);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query).Must(query => query.DateFrom is null || query.DateTo is null || query.DateFrom <= query.DateTo)
            .WithMessage("Başlangıç tarihi bitişten sonra olamaz.");
    }
}

public class ListAuditOperationsQueryHandler : IRequestHandler<ListAuditOperationsQuery, AuditOperationPageDto>
{
    private readonly IApplicationDbContext _context;

    public ListAuditOperationsQueryHandler(IApplicationDbContext context) => _context = context;

    public async Task<AuditOperationPageDto> Handle(ListAuditOperationsQuery request, CancellationToken cancellationToken)
    {
        var query = _context.AuditLogs.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(log => (log.EntityLabel != null && log.EntityLabel.Contains(term)) || log.EntityType.Contains(term)
                || (log.ActorName != null && log.ActorName.Contains(term)) || (log.EntityId != null && log.EntityId == term));
        }

        if (!string.IsNullOrWhiteSpace(request.UserId))
        {
            query = query.Where(log => log.ActorId == request.UserId);
        }

        if (!string.IsNullOrWhiteSpace(request.Module))
        {
            query = query.Where(log => log.Module == request.Module);
        }

        if (!string.IsNullOrWhiteSpace(request.Action))
        {
            query = query.Where(log => log.Action == request.Action);
        }

        if (request.DateFrom is DateOnly from)
        {
            var start = TurkeyDay.Start(from);
            query = query.Where(log => log.CreatedAt >= start);
        }

        if (request.DateTo is DateOnly to)
        {
            var end = TurkeyDay.Start(to.AddDays(1));
            query = query.Where(log => log.CreatedAt < end);
        }

        // İşlem = aynı CorrelationId; satır Id'si zamanla arttığı için en büyük Id işlemi sıralar.
        var groups = query.GroupBy(log => log.CorrelationId).Select(group => new { CorrelationId = group.Key, LastId = group.Max(log => log.Id) });
        var total = await groups.CountAsync(cancellationToken);
        var page = await groups.OrderByDescending(group => group.LastId)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(group => group.CorrelationId)
            .ToListAsync(cancellationToken);
        var rows = await _context.AuditLogs.AsNoTracking()
            .Where(log => page.Contains(log.CorrelationId))
            .ToListAsync(cancellationToken);
        var byId = rows.GroupBy(log => log.CorrelationId).ToDictionary(group => group.Key, group => group.OrderBy(log => log.Id).ToList());

        return new AuditOperationPageDto
        {
            Items = page.Where(byId.ContainsKey).Select(id => AuditOperations.Summarize(id, byId[id])).ToList(),
            TotalCount = total,
            Page = request.Page,
            PageSize = request.PageSize
        };
    }
}

internal static class AuditOperations
{
    public static AuditOperationDto Summarize(string correlationId, IReadOnlyList<AuditLog> rows)
    {
        var first = rows[0];
        var actions = rows.Select(row => row.Action).Distinct().ToList();
        // Özet asıl kaydı gösterir: istekte yan etki olarak açılan numara serileri geri planda kalır.
        var primary = rows.Where(row => row.EntityType != "NumberSeries").ToList();
        var labelled = primary.FirstOrDefault(row => row.EntityLabel is not null) ?? primary.FirstOrDefault()
            ?? rows.FirstOrDefault(row => row.EntityLabel is not null) ?? first;
        var head = $"{labelled.EntityType}{(labelled.EntityLabel is null ? string.Empty : $" {labelled.EntityLabel}")}";
        return new AuditOperationDto
        {
            CorrelationId = correlationId,
            CreatedAt = rows[^1].CreatedAt,
            ActorId = first.ActorId,
            ActorName = first.ActorName ?? AuditCatalog.SystemActor,
            Action = actions.Count == 1 ? actions[0] : AuditActions.Mixed,
            Modules = rows.Select(row => row.Module).Distinct().ToList(),
            Summary = rows.Count == 1 ? head : $"{head} ve {rows.Count - 1} kayıt daha",
            EntryCount = rows.Count,
            IpAddress = first.IpAddress,
            RequestPath = first.RequestPath
        };
    }
}

public class AuditEntryDto
{
    public long Id { get; init; }

    public DateTimeOffset CreatedAt { get; init; }

    public string Action { get; init; } = string.Empty;

    public string Module { get; init; } = string.Empty;

    public string EntityType { get; init; } = string.Empty;

    public string? EntityId { get; init; }

    public string? EntityLabel { get; init; }

    public IReadOnlyList<AuditChange> Changes { get; init; } = [];
}

public class AuditOperationDetailDto
{
    public AuditOperationDto Operation { get; init; } = new();

    public IReadOnlyList<AuditEntryDto> Entries { get; init; } = [];

    /// <summary>500'den fazla satır varsa yalnız ilk 500 döner.</summary>
    public bool Truncated { get; init; }
}

[Authorize(Roles = RoleSets.Admin)]
public record GetAuditOperationQuery(string CorrelationId) : IRequest<AuditOperationDetailDto>;

public class GetAuditOperationQueryHandler : IRequestHandler<GetAuditOperationQuery, AuditOperationDetailDto>
{
    private const int MaxEntries = 500;
    private readonly IApplicationDbContext _context;

    public GetAuditOperationQueryHandler(IApplicationDbContext context) => _context = context;

    public async Task<AuditOperationDetailDto> Handle(GetAuditOperationQuery request, CancellationToken cancellationToken)
    {
        var rows = await _context.AuditLogs.AsNoTracking()
            .Where(log => log.CorrelationId == request.CorrelationId)
            .OrderBy(log => log.Id)
            .Take(MaxEntries + 1)
            .ToListAsync(cancellationToken);
        if (rows.Count == 0)
        {
            throw new NotFoundException(request.CorrelationId, "İşlem");
        }

        var shown = rows.Take(MaxEntries).ToList();
        return new AuditOperationDetailDto
        {
            Operation = AuditOperations.Summarize(request.CorrelationId, shown),
            Entries = shown.Select(row => new AuditEntryDto
            {
                Id = row.Id,
                CreatedAt = row.CreatedAt,
                Action = row.Action,
                Module = row.Module,
                EntityType = row.EntityType,
                EntityId = row.EntityId,
                EntityLabel = row.EntityLabel,
                Changes = AuditCatalog.Deserialize(row.Changes)
            }).ToList(),
            Truncated = rows.Count > MaxEntries
        };
    }
}

/// <summary>Tarayıcıda üretilen Excel/CSV dışa aktarımını işlem geçmişine yazar.</summary>
[Authorize(Roles = RoleSets.AllStaff)]
public record RecordExportCommand : IRequest
{
    /// <summary>Ekran veya liste anahtarı (ör. stockCards).</summary>
    public string Screen { get; init; } = string.Empty;

    /// <summary>Dosya adı veya ekran başlığı.</summary>
    public string Label { get; init; } = string.Empty;

    public int RowCount { get; init; }

    /// <summary>Tüm kayıtlar veya seçili kayıtlar.</summary>
    public string? Scope { get; init; }

    /// <summary>Aktif filtrelerin okunur özeti.</summary>
    public string? Filters { get; init; }
}

public class RecordExportCommandValidator : AbstractValidator<RecordExportCommand>
{
    public RecordExportCommandValidator()
    {
        RuleFor(command => command.Screen).NotEmpty().MaximumLength(64);
        RuleFor(command => command.Label).NotEmpty().MaximumLength(200);
        RuleFor(command => command.RowCount).GreaterThanOrEqualTo(0);
        RuleFor(command => command.Scope).MaximumLength(64);
        RuleFor(command => command.Filters).MaximumLength(1000);
    }
}

public class RecordExportCommandHandler : IRequestHandler<RecordExportCommand>
{
    private readonly IAuditTrail _audit;

    public RecordExportCommandHandler(IAuditTrail audit) => _audit = audit;

    public Task Handle(RecordExportCommand request, CancellationToken cancellationToken)
    {
        var changes = new List<AuditChange>
        {
            new("Screen", "Ekran", null, request.Screen),
            new("RowCount", "Satır", null, request.RowCount.ToString(System.Globalization.CultureInfo.InvariantCulture))
        };
        if (!string.IsNullOrWhiteSpace(request.Scope))
        {
            changes.Add(new AuditChange("Scope", "Kapsam", null, request.Scope));
        }

        if (!string.IsNullOrWhiteSpace(request.Filters))
        {
            changes.Add(new AuditChange("Filters", "Filtreler", null, request.Filters));
        }

        return _audit.RecordAsync(AuditActions.Export, "export", "Export", null, request.Label, changes);
    }
}
