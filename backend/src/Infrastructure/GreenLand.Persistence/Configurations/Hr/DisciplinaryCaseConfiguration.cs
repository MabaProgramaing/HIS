using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class DisciplinaryCaseConfiguration : IEntityTypeConfiguration<DisciplinaryCase>
{
    public void Configure(EntityTypeBuilder<DisciplinaryCase> builder)
    {
        builder.ToTable("DisciplinaryCases", "hr");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.ReportedBy).HasMaxLength(200).IsRequired();
        builder.Property(c => c.IncidentDate).IsRequired();
        builder.Property(c => c.Description).HasMaxLength(4000).IsRequired();
        builder.Property(c => c.Severity).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(c => c.HearingNotes).HasMaxLength(2000);
        builder.Property(c => c.DecisionSummary).HasMaxLength(2000);
        builder.Property(c => c.ClosureNotes).HasMaxLength(2000);

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(c => c.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(c => c.InvestigatorId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => c.EmployeeId);
        builder.HasIndex(c => c.Status);
        builder.HasIndex(c => c.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
