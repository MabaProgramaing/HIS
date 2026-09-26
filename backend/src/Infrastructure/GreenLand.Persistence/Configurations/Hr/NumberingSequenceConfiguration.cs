using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class NumberingSequenceConfiguration : IEntityTypeConfiguration<NumberingSequence>
{
    public void Configure(EntityTypeBuilder<NumberingSequence> builder)
    {
        builder.ToTable("NumberingSequences", "hr");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.SequenceType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(s => s.Prefix).HasMaxLength(20).IsRequired();
        builder.Property(s => s.NextValue).IsRequired();
        builder.Property(s => s.Padding).IsRequired();
        builder.Property(s => s.IsActive).IsRequired();

        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.RowVersion).IsConcurrencyToken();

        builder.HasOne<Facility>()
            .WithMany()
            .HasForeignKey(s => s.FacilityId)
            .OnDelete(DeleteBehavior.Restrict);

        // "Only one active sequence per type per facility" is enforced HERE (HIS-239). The note that used to
        // stand in this place said a unique index "cannot" do it, and CreateNumberingSequenceCommandHandler
        // repeated the claim citing this file, so the wrong conclusion was written twice. Its premise is true:
        // Postgres treats NULL FacilityId values as distinct, so a plain unique index would let two
        // company-wide sequences for one type coexist. Its conclusion does not follow -- since PostgreSQL 15 an
        // index can say NULLS NOT DISTINCT, and BudgetLineConfiguration four files away solves the identical
        // subtlety with a pair of filtered unique indexes, which is the fallback for an estate that cannot
        // assume 15+.
        //
        // Both preconditions were MEASURED rather than assumed, because another product compiling this call
        // proves nothing about this build: the stack runs PostgreSQL 18.6 (docker-compose.yml and ci.yml both
        // pin postgres:18) and Npgsql.EntityFrameworkCore.PostgreSQL 10.0.3 emits it.
        // NumberingSequenceUniquenessTests reads the DDL back out of pg_indexes and asserts both, so if either
        // ever stops holding a test says so rather than the constraint quietly disappearing.
        //
        // Filtered on IsDeleted because every AuditableEntity carries a global soft-delete query filter: the
        // handler's pre-check cannot see a retired row and an unfiltered index could, so the two would disagree
        // about which rows exist and a retired sequence could never be replaced. 152 of this estate's 275
        // unique indexes already pair IsUnique with this same filter.
        //
        // It replaces the plain (SequenceType, FacilityId) index rather than joining it, because the planner
        // uses this one for the resolver's own lookup -- asserted rather than assumed, by an EXPLAIN with
        // sequential scans off.
        builder.HasIndex(s => new { s.SequenceType, s.FacilityId })
            .IsUnique()
            .AreNullsDistinct(false)
            .HasFilter("\"IsDeleted\" = false");

        builder.HasIndex(s => s.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
