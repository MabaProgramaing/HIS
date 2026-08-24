using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class PrivilegeHistoryConfiguration : IEntityTypeConfiguration<PrivilegeHistory>
{
    public void Configure(EntityTypeBuilder<PrivilegeHistory> builder)
    {
        builder.ToTable("PrivilegeHistories", "hr");

        builder.HasKey(h => h.Id);

        builder.Property(h => h.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(h => h.Restrictions).HasMaxLength(2000);
        builder.Property(h => h.Conditions).HasMaxLength(2000);

        builder.Property(h => h.CreatedAt).IsRequired();
        builder.Property(h => h.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(h => h.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalPrivilege>().WithMany().HasForeignKey(h => h.ClinicalPrivilegeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PrivilegeRequest>().WithMany().HasForeignKey(h => h.PrivilegeRequestId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(h => h.EmployeeId);
        builder.HasIndex(h => h.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
