using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class PrepaidScheduleConfiguration : IEntityTypeConfiguration<PrepaidSchedule>
{
    public void Configure(EntityTypeBuilder<PrepaidSchedule> builder)
    {
        builder.ToTable("PrepaidSchedules", "billing");

        builder.HasKey(s => s.Id);
        builder.HasOne<Company>().WithMany().HasForeignKey(s => s.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(s => s.CompanyId);

        builder.Property(s => s.Number).HasMaxLength(64).IsRequired();
        builder.Property(s => s.Type).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(s => s.Description).HasMaxLength(1000);

        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.RowVersion).IsConcurrencyToken();

        builder.HasOne<Account>().WithMany().HasForeignKey(s => s.PrepaidAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>().WithMany().HasForeignKey(s => s.RecognitionAccountId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => s.Number).IsUnique();

        // TotalAmount is a derived, not-mapped property (Lines.Sum) -- EF would otherwise try to map
        // it as a column since it has a public getter.
        builder.Ignore(s => s.TotalAmount);

        builder.HasMany(s => s.Lines)
            .WithOne()
            .HasForeignKey(l => l.PrepaidScheduleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(s => s.Lines)
            .HasField("_lines")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
