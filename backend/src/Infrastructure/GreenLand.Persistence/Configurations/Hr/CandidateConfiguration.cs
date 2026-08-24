using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class CandidateConfiguration : IEntityTypeConfiguration<Candidate>
{
    public void Configure(EntityTypeBuilder<Candidate> builder)
    {
        builder.ToTable("Candidates", "hr");

        builder.HasKey(c => c.Id);

        builder.OwnsOne(c => c.Name, name =>
        {
            name.Property(n => n.FirstName).HasColumnName("FirstName").HasMaxLength(100).IsRequired();
            name.Property(n => n.LastName).HasColumnName("LastName").HasMaxLength(100).IsRequired();
            name.Property(n => n.MiddleName).HasColumnName("MiddleName").HasMaxLength(100);
        });

        builder.Property(c => c.CandidateNumber).HasMaxLength(64).IsRequired();
        builder.Property(c => c.Email).HasMaxLength(256).IsRequired();
        builder.Property(c => c.Phone).HasMaxLength(32);
        builder.Property(c => c.Gender).HasConversion<string>().HasMaxLength(10);
        builder.Property(c => c.Nationality).HasMaxLength(100);
        builder.Property(c => c.NationalId).HasMaxLength(64);
        builder.Property(c => c.PassportNumber).HasMaxLength(64);
        builder.Property(c => c.CurrentEmployer).HasMaxLength(300);
        builder.Property(c => c.CurrentJobTitle).HasMaxLength(200);
        builder.Property(c => c.CurrentSalary).HasPrecision(18, 2);
        builder.Property(c => c.ExpectedSalary).HasPrecision(18, 2);
        builder.Property(c => c.Specialty).HasMaxLength(200);
        builder.Property(c => c.SkillsSummary).HasMaxLength(4000);
        builder.Property(c => c.LicensesSummary).HasMaxLength(4000);
        builder.Property(c => c.CertificationsSummary).HasMaxLength(4000);
        builder.Property(c => c.RecruitmentSource).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(c => c.Notes).HasMaxLength(4000);
        builder.Property(c => c.BlacklistReason).HasMaxLength(1000);

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(c => c.ReferredByEmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => c.CandidateNumber).IsUnique();
        builder.HasIndex(c => c.Email);
        builder.HasIndex(c => c.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
