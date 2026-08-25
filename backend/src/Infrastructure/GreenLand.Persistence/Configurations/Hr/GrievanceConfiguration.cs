using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class GrievanceConfiguration : IEntityTypeConfiguration<Grievance>
{
    public void Configure(EntityTypeBuilder<Grievance> builder)
    {
        builder.ToTable("Grievances", "hr");

        builder.HasKey(g => g.Id);

        builder.Property(g => g.Category).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(g => g.Description).HasMaxLength(4000).IsRequired();
        builder.Property(g => g.FiledDate).IsRequired();
        builder.Property(g => g.ConfidentialityLevel).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(g => g.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(g => g.EscalationReason).HasMaxLength(2000);
        builder.Property(g => g.ResolutionOutcome).HasMaxLength(2000);
        builder.Property(g => g.ResolutionNotes).HasMaxLength(2000);
        builder.Property(g => g.DismissalReason).HasMaxLength(2000);
        builder.Property(g => g.AppealReason).HasMaxLength(2000);
        builder.Property(g => g.AppealOutcome).HasMaxLength(2000);

        builder.Property(g => g.CreatedAt).IsRequired();
        builder.Property(g => g.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(g => g.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(g => g.AgainstEmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(g => g.InvestigatorId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(g => g.EmployeeId);
        builder.HasIndex(g => g.Status);
        builder.HasIndex(g => g.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
