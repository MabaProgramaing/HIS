using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class RecurringJournalTemplateConfiguration : IEntityTypeConfiguration<RecurringJournalTemplate>
{
    public void Configure(EntityTypeBuilder<RecurringJournalTemplate> builder)
    {
        builder.ToTable("RecurringJournalTemplates", "billing");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.Code).HasMaxLength(32).IsRequired();
        builder.Property(t => t.Name).HasMaxLength(200).IsRequired();
        builder.Property(t => t.Description).HasMaxLength(1000);
        builder.Property(t => t.Frequency).HasConversion<string>().HasMaxLength(16);
        builder.Property(t => t.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Ignore(t => t.IsScheduled);

        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.RowVersion).IsConcurrencyToken();

        builder.HasMany(t => t.Lines).WithOne().HasForeignKey(l => l.TemplateId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(t => t.Lines).HasField("_lines").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(t => t.Code).IsUnique();
        builder.HasIndex(t => new { t.Status, t.NextRunDate });
    }
}

public sealed class RecurringJournalTemplateLineConfiguration : IEntityTypeConfiguration<RecurringJournalTemplateLine>
{
    public void Configure(EntityTypeBuilder<RecurringJournalTemplateLine> builder)
    {
        builder.ToTable("RecurringJournalTemplateLines", "billing");

        builder.HasKey(l => l.Id);
        builder.HasOne<Company>().WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(l => l.CompanyId);

        builder.Property(l => l.Debit).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.Credit).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.Description).HasMaxLength(500);

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<Account>().WithMany().HasForeignKey(l => l.AccountId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => new { l.TemplateId, l.LineNumber }).IsUnique();
        builder.HasIndex(l => l.AccountId);
    }
}

public sealed class RecurringJournalRunConfiguration : IEntityTypeConfiguration<RecurringJournalRun>
{
    public void Configure(EntityTypeBuilder<RecurringJournalRun> builder)
    {
        builder.ToTable("RecurringJournalRuns", "billing");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.GeneratedAt).IsRequired();
        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<RecurringJournalTemplate>().WithMany().HasForeignKey(r => r.TemplateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<JournalEntry>().WithMany().HasForeignKey(r => r.JournalEntryId).OnDelete(DeleteBehavior.Restrict);

        // The idempotency key (spec §164): one entry per template per occurrence, whoever tries to make a second.
        builder.HasIndex(r => new { r.TemplateId, r.OccurrenceDate }).IsUnique();
        builder.HasIndex(r => r.JournalEntryId);
    }
}
