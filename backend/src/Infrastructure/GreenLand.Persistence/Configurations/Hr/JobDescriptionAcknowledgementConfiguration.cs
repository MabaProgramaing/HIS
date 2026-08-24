using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class JobDescriptionAcknowledgementConfiguration : IEntityTypeConfiguration<JobDescriptionAcknowledgement>
{
    public void Configure(EntityTypeBuilder<JobDescriptionAcknowledgement> builder)
    {
        builder.ToTable("JobDescriptionAcknowledgements", "hr");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.SignedBy).HasMaxLength(256).IsRequired();

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasOne<JobDescription>().WithMany().HasForeignKey(a => a.JobDescriptionId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Employee>().WithMany().HasForeignKey(a => a.EmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => new { a.JobDescriptionId, a.EmployeeId }).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(a => a.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
