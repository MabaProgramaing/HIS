using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class OnCallActivationConfiguration : IEntityTypeConfiguration<OnCallActivation>
{
    public void Configure(EntityTypeBuilder<OnCallActivation> builder)
    {
        builder.ToTable("OnCallActivations", "hr");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.CallTime).IsRequired();
        builder.Property(a => a.Allowance).HasPrecision(10, 2);

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasOne<OnCallAssignment>().WithMany().HasForeignKey(a => a.OnCallAssignmentId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(a => a.OnCallAssignmentId);
        builder.HasIndex(a => a.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
