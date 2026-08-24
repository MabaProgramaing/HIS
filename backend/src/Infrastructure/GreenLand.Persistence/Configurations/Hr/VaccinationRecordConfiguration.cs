using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class VaccinationRecordConfiguration : IEntityTypeConfiguration<VaccinationRecord>
{
    public void Configure(EntityTypeBuilder<VaccinationRecord> builder)
    {
        builder.ToTable("VaccinationRecords", "hr");

        builder.HasKey(v => v.Id);

        builder.Property(v => v.VaccineName).HasMaxLength(200).IsRequired();
        builder.Property(v => v.DoseNumber).IsRequired();
        builder.Property(v => v.DateAdministered).IsRequired();
        builder.Property(v => v.AdministeredBy).HasMaxLength(200);
        builder.Property(v => v.BatchLotNumber).HasMaxLength(100);
        builder.Property(v => v.TiterResult).HasMaxLength(200);
        builder.Property(v => v.ImmunityStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(v => v.Notes).HasMaxLength(1000);

        builder.Property(v => v.CreatedAt).IsRequired();
        builder.Property(v => v.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(v => v.EmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(v => v.EmployeeId);
        builder.HasIndex(v => v.BoosterDueDate);
        builder.HasIndex(v => v.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
