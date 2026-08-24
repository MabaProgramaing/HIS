using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class InterviewPanelMemberConfiguration : IEntityTypeConfiguration<InterviewPanelMember>
{
    public void Configure(EntityTypeBuilder<InterviewPanelMember> builder)
    {
        builder.ToTable("InterviewPanelMembers", "hr");

        builder.HasKey(m => m.Id);

        builder.Property(m => m.ConflictOfInterestNotes).HasMaxLength(1000);

        builder.Property(m => m.CreatedAt).IsRequired();
        builder.Property(m => m.RowVersion).IsConcurrencyToken();

        builder.HasOne<Interview>().WithMany().HasForeignKey(m => m.InterviewId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Employee>().WithMany().HasForeignKey(m => m.EmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(m => m.InterviewId);
        builder.HasIndex(m => new { m.InterviewId, m.EmployeeId }).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(m => m.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
