using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class HrTicketConfiguration : IEntityTypeConfiguration<HrTicket>
{
    public void Configure(EntityTypeBuilder<HrTicket> builder)
    {
        builder.ToTable("HrTickets", "hr");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.TicketNumber).HasMaxLength(32).IsRequired();
        builder.Property(t => t.Category).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(t => t.Priority).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(t => t.Subject).HasMaxLength(300).IsRequired();
        builder.Property(t => t.Description).HasMaxLength(4000).IsRequired();
        builder.Property(t => t.DueBy).IsRequired();
        builder.Property(t => t.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(t => t.EscalationReason).HasMaxLength(2000);
        builder.Property(t => t.ResolutionNotes).HasMaxLength(4000);

        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(t => t.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(t => t.AssignedAgentEmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(t => t.TicketNumber).IsUnique();
        builder.HasIndex(t => t.EmployeeId);
        builder.HasIndex(t => t.AssignedAgentEmployeeId);
        builder.HasIndex(t => t.Status);
        builder.HasIndex(t => t.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
