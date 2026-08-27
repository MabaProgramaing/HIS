using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class WorkAuthorizationConfiguration : IEntityTypeConfiguration<WorkAuthorization>
{
    public void Configure(EntityTypeBuilder<WorkAuthorization> builder)
    {
        builder.ToTable("WorkAuthorizations", "hr");

        builder.HasKey(w => w.Id);

        builder.Property(w => w.AuthorizationType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(w => w.DocumentNumber).HasMaxLength(100).IsRequired();
        builder.Property(w => w.IssuingAuthority).HasMaxLength(300).IsRequired();
        builder.Property(w => w.SponsorName).HasMaxLength(300);
        builder.Property(w => w.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(w => w.Notes).HasMaxLength(2000);

        builder.Property(w => w.CreatedAt).IsRequired();
        builder.Property(w => w.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(w => w.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WorkAuthorization>().WithMany().HasForeignKey(w => w.SupersedesWorkAuthorizationId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(w => w.EmployeeId);
        builder.HasIndex(w => w.ExpirationDate);
        builder.HasIndex(w => w.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
