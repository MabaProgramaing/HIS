using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class ResignationRequestConfiguration : IEntityTypeConfiguration<ResignationRequest>
{
    public void Configure(EntityTypeBuilder<ResignationRequest> builder)
    {
        builder.ToTable("ResignationRequests", "hr");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.Reason).HasMaxLength(2000);
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(r => r.DecisionComments).HasMaxLength(2000);

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(r => r.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<OffboardingCase>().WithMany().HasForeignKey(r => r.OffboardingCaseId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => r.EmployeeId);
        builder.HasIndex(r => r.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
