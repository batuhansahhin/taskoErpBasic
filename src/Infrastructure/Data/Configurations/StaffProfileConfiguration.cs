using Tasko.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Tasko.Infrastructure.Data.Configurations;

public class StaffProfileConfiguration : IEntityTypeConfiguration<StaffProfile>
{
    public void Configure(EntityTypeBuilder<StaffProfile> builder)
    {
        builder.ToTable("StaffProfiles");
        builder.Property(profile => profile.UserId).HasMaxLength(StaffProfile.UserIdMaxLength).IsRequired();
        builder.HasIndex(profile => profile.UserId).IsUnique();
        builder.Property(profile => profile.FirstName).HasMaxLength(StaffProfile.NameMaxLength).IsRequired();
        builder.Property(profile => profile.LastName).HasMaxLength(StaffProfile.NameMaxLength).IsRequired();
        builder.Property(profile => profile.Phone).HasMaxLength(StaffProfile.PhoneMaxLength);
        builder.Property(profile => profile.Title).HasMaxLength(StaffProfile.TitleMaxLength);
        builder.Property(profile => profile.Address).HasMaxLength(StaffProfile.AddressMaxLength);
        builder.Property(profile => profile.BloodType).HasMaxLength(StaffProfile.BloodTypeMaxLength);
        builder.Property(profile => profile.EmergencyContactName).HasMaxLength(StaffProfile.ContactNameMaxLength);
        builder.Property(profile => profile.EmergencyContactPhone).HasMaxLength(StaffProfile.PhoneMaxLength);
    }
}
