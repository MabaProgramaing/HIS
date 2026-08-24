using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class CallBackEventConfiguration : IEntityTypeConfiguration<CallBackEvent>
{
    public void Configure(EntityTypeBuilder<CallBackEvent> builder)
    {
        builder.ToTable("CallBackEvents", "hr");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.CallTime).IsRequired();
        builder.Property(c => c.Reason).HasMaxLength(1000).IsRequired();
        builder.Property(c => c.WorkedHours).HasPrecision(6, 2);
        builder.Property(c => c.Compensation).HasPrecision(10, 2);
        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(c => c.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(c => c.CalledByEmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => new { c.EmployeeId, c.CallTime });
        builder.HasIndex(c => c.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
