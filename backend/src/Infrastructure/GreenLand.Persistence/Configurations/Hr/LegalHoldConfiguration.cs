using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class LegalHoldConfiguration : IEntityTypeConfiguration<LegalHold>
{
    public void Configure(EntityTypeBuilder<LegalHold> builder)
    {
        builder.ToTable("LegalHolds", "hr");

        builder.HasKey(h => h.Id);

        builder.Property(h => h.Reason).IsRequired().HasMaxLength(2000);
        builder.Property(h => h.CaseReference).HasMaxLength(200);
        builder.Property(h => h.PlacedByUserId).IsRequired();
        builder.Property(h => h.PlacedAt).IsRequired();

        builder.Property(h => h.CreatedAt).IsRequired();
        builder.Property(h => h.RowVersion).IsConcurrencyToken();

        builder.Ignore(h => h.IsActive);

        builder.HasOne<Employee>()
            .WithMany()
            .HasForeignKey(h => h.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(h => h.EmployeeId);
        builder.HasIndex(h => h.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
