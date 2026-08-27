using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class DisciplinaryActionConfiguration : IEntityTypeConfiguration<DisciplinaryAction>
{
    public void Configure(EntityTypeBuilder<DisciplinaryAction> builder)
    {
        builder.ToTable("DisciplinaryActions", "hr");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.ActionType).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(a => a.Description).HasMaxLength(2000).IsRequired();
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(a => a.HrApprovedBy).HasMaxLength(200);
        builder.Property(a => a.HrRejectionReason).HasMaxLength(2000);
        builder.Property(a => a.AppealReason).HasMaxLength(2000);
        builder.Property(a => a.AppealOutcome).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.AppealNotes).HasMaxLength(2000);
        builder.Property(a => a.AcknowledgedBy).HasMaxLength(200);

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasOne<DisciplinaryCase>().WithMany().HasForeignKey(a => a.CaseId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(a => a.CaseId);
        builder.HasIndex(a => a.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
