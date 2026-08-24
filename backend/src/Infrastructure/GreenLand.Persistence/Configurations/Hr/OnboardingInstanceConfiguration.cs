using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class OnboardingInstanceConfiguration : IEntityTypeConfiguration<OnboardingInstance>
{
    public void Configure(EntityTypeBuilder<OnboardingInstance> builder)
    {
        builder.ToTable("OnboardingInstances", "hr");

        builder.HasKey(i => i.Id);

        builder.Property(i => i.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(i => i.StartedOn).IsRequired();

        builder.Property(i => i.CreatedAt).IsRequired();
        builder.Property(i => i.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(i => i.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<OnboardingTemplate>().WithMany().HasForeignKey(i => i.TemplateId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(i => i.EmployeeId);
        builder.HasIndex(i => i.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
