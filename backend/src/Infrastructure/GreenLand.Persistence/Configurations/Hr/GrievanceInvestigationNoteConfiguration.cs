using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class GrievanceInvestigationNoteConfiguration : IEntityTypeConfiguration<GrievanceInvestigationNote>
{
    public void Configure(EntityTypeBuilder<GrievanceInvestigationNote> builder)
    {
        builder.ToTable("GrievanceInvestigationNotes", "hr");

        builder.HasKey(n => n.Id);

        builder.Property(n => n.Note).HasMaxLength(4000).IsRequired();
        builder.Property(n => n.RecordedBy).HasMaxLength(200).IsRequired();
        builder.Property(n => n.RecordedAt).IsRequired();

        builder.Property(n => n.CreatedAt).IsRequired();
        builder.Property(n => n.RowVersion).IsConcurrencyToken();

        builder.HasOne<Grievance>().WithMany().HasForeignKey(n => n.GrievanceId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(n => n.GrievanceId);
        builder.HasIndex(n => n.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
