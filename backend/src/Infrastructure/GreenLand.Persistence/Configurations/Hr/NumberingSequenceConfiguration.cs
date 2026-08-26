using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class NumberingSequenceConfiguration : IEntityTypeConfiguration<NumberingSequence>
{
    public void Configure(EntityTypeBuilder<NumberingSequence> builder)
    {
        builder.ToTable("NumberingSequences", "hr");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.SequenceType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(s => s.Prefix).HasMaxLength(20).IsRequired();
        builder.Property(s => s.NextValue).IsRequired();
        builder.Property(s => s.Padding).IsRequired();
        builder.Property(s => s.IsActive).IsRequired();

        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.RowVersion).IsConcurrencyToken();

        builder.HasOne<Facility>()
            .WithMany()
            .HasForeignKey(s => s.FacilityId)
            .OnDelete(DeleteBehavior.Restrict);

        // Not a unique index: Postgres treats NULL FacilityId values as distinct, so it cannot enforce
        // "only one active company-wide sequence per type" -- that's checked in the command handler instead,
        // the same pre-check-then-fail shape CreateCostCenterCommandHandler already uses for CostCenter.Code.
        builder.HasIndex(s => new { s.SequenceType, s.FacilityId });
        builder.HasIndex(s => s.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
