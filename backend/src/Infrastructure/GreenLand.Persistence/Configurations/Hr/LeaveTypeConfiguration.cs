using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class LeaveTypeConfiguration : IEntityTypeConfiguration<LeaveType>
{
    public void Configure(EntityTypeBuilder<LeaveType> builder)
    {
        builder.ToTable("LeaveTypes", "hr");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.Code).HasMaxLength(32).IsRequired();
        builder.Property(t => t.Name).HasMaxLength(200).IsRequired();
        builder.Property(t => t.ArabicName).HasMaxLength(200);
        builder.Property(t => t.IsPaid).IsRequired();
        builder.Property(t => t.IsActive).IsRequired();
        builder.Property(t => t.IsUsedForLateArrivalDeduction).IsRequired();

        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.RowVersion).IsConcurrencyToken();

        builder.HasIndex(t => t.Code).IsUnique();
        builder.HasIndex(t => t.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
