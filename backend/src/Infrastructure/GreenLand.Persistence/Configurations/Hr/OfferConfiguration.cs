using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class OfferConfiguration : IEntityTypeConfiguration<Offer>
{
    public void Configure(EntityTypeBuilder<Offer> builder)
    {
        builder.ToTable("Offers", "hr");

        builder.HasKey(o => o.Id);

        builder.Property(o => o.OfferNumber).HasMaxLength(64).IsRequired();
        builder.Property(o => o.ContractType).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(o => o.Salary).HasPrecision(18, 2);
        builder.Property(o => o.AllowancesTotal).HasPrecision(18, 2);
        builder.Property(o => o.BenefitsSummary).HasMaxLength(2000);
        builder.Property(o => o.Conditions).HasMaxLength(4000);
        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(o => o.DeclineReason).HasMaxLength(1000);
        builder.Property(o => o.WithdrawReason).HasMaxLength(1000);

        builder.Property(o => o.CreatedAt).IsRequired();
        builder.Property(o => o.RowVersion).IsConcurrencyToken();

        builder.HasOne<JobApplication>().WithMany().HasForeignKey(o => o.ApplicationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Position>().WithMany().HasForeignKey(o => o.PositionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Offer>().WithMany().HasForeignKey(o => o.SupersedesOfferId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(o => o.ApprovedByEmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(o => o.OfferNumber).IsUnique();
        builder.HasIndex(o => o.ApplicationId);
        builder.HasIndex(o => o.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
