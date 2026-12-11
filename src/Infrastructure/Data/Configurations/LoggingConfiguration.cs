using Tasko.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Tasko.Infrastructure.Data.Configurations;

public class SystemLogConfiguration : IEntityTypeConfiguration<SystemLog>
{
    public void Configure(EntityTypeBuilder<SystemLog> builder)
    {
        builder.ToTable("SystemLogs");
        builder.HasKey(log => log.Id);
        builder.Property(log => log.Level).HasMaxLength(32).IsRequired();
        builder.Property(log => log.Message).HasMaxLength(SystemLog.MessageMaxLength).IsRequired();
        builder.Property(log => log.Exception).HasMaxLength(SystemLog.ExceptionMaxLength);
        builder.Property(log => log.UserId).HasMaxLength(SystemLog.UserIdMaxLength);
        builder.Property(log => log.RequestPath).HasMaxLength(SystemLog.RequestPathMaxLength);
        builder.Property(log => log.Source).HasMaxLength(SystemLog.SourceMaxLength);
        builder.HasIndex(log => log.CreatedAt);
        builder.HasIndex(log => new { log.Level, log.CreatedAt });
    }
}

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");
        builder.HasKey(log => log.Id);
        builder.Property(log => log.CorrelationId).HasMaxLength(AuditLog.CorrelationIdMaxLength).IsRequired();
        builder.Property(log => log.ActorId).HasMaxLength(AuditLog.ActorIdMaxLength);
        builder.Property(log => log.ActorName).HasMaxLength(AuditLog.ActorNameMaxLength);
        builder.Property(log => log.Action).HasMaxLength(AuditLog.ActionMaxLength).IsRequired();
        builder.Property(log => log.Module).HasMaxLength(AuditLog.ModuleMaxLength).IsRequired();
        builder.Property(log => log.EntityType).HasMaxLength(AuditLog.EntityTypeMaxLength).IsRequired();
        builder.Property(log => log.EntityId).HasMaxLength(AuditLog.EntityIdMaxLength);
        builder.Property(log => log.EntityLabel).HasMaxLength(AuditLog.EntityLabelMaxLength);
        builder.Property(log => log.IpAddress).HasMaxLength(AuditLog.IpAddressMaxLength);
        builder.Property(log => log.RequestPath).HasMaxLength(AuditLog.RequestPathMaxLength);
        builder.HasIndex(log => log.CreatedAt);
        builder.HasIndex(log => log.CorrelationId);
        builder.HasIndex(log => new { log.ActorId, log.CreatedAt });
        builder.HasIndex(log => new { log.Module, log.CreatedAt });
    }
}
