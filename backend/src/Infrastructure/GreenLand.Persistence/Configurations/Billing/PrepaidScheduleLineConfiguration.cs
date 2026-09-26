using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class PrepaidScheduleLineConfiguration : IEntityTypeConfiguration<PrepaidScheduleLine>
{
    public void Configure(EntityTypeBuilder<PrepaidScheduleLine> builder)
    {
        builder.ToTable("PrepaidScheduleLines", "billing");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.Amount).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.Recognized).IsRequired();

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<FiscalPeriod>().WithMany().HasForeignKey(l => l.FiscalPeriodId).OnDelete(DeleteBehavior.Restrict);

        // JournalEntryId is deliberately a plain nullable column, not an FK relationship -- the same
        // choice Cheque's own JournalEntryId already made (a reference with no navigation property).
        builder.HasIndex(l => new { l.PrepaidScheduleId, l.FiscalPeriodId });
    }
}
