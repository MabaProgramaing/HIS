using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class ServiceBreakConfiguration : IEntityTypeConfiguration<ServiceBreak>
{
    public void Configure(EntityTypeBuilder<ServiceBreak> builder)
    {
        builder.ToTable("ServiceBreaks", "hr");

        builder.HasKey(b => b.Id);

        builder.Property(b => b.BreakStart).IsRequired();
        builder.Property(b => b.BreakEnd);
        builder.Property(b => b.Reason).HasMaxLength(500).IsRequired();
        builder.Property(b => b.CountsAgainstSeniority).IsRequired();
        builder.Property(b => b.CountsAgainstLeave).IsRequired();
        builder.Property(b => b.CountsAgainstBenefits).IsRequired();
        builder.Property(b => b.CountsAgainstEndOfService).IsRequired();
        builder.Property(b => b.Notes).HasMaxLength(2000);

        builder.Property(b => b.CreatedAt).IsRequired();
        builder.Property(b => b.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(b => b.EmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(b => b.EmployeeId);
        builder.HasIndex(b => b.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
