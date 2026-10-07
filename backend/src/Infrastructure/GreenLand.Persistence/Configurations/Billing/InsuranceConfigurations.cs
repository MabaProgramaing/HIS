using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Emr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class InsurancePayerConfiguration : IEntityTypeConfiguration<InsurancePayer>
{
    public void Configure(EntityTypeBuilder<InsurancePayer> builder)
    {
        builder.ToTable("InsurancePayers", "billing");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).IsRequired().HasMaxLength(InsurancePayer.MaxCodeLength);
        builder.Property(x => x.NameEn).IsRequired().HasMaxLength(InsurancePayer.MaxNameLength);
        builder.Property(x => x.NameAr).HasMaxLength(InsurancePayer.MaxNameLength);
        builder.Property(x => x.Kind).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.Code).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => x.CustomerId).IsUnique();
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class PayerPlanConfiguration : IEntityTypeConfiguration<PayerPlan>
{
    public void Configure(EntityTypeBuilder<PayerPlan> builder)
    {
        builder.ToTable("PayerPlans", "billing");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).IsRequired().HasMaxLength(PayerPlan.MaxCodeLength);
        builder.Property(x => x.NameEn).IsRequired().HasMaxLength(PayerPlan.MaxNameLength);
        builder.Property(x => x.NameAr).HasMaxLength(PayerPlan.MaxNameLength);
        builder.Property(x => x.VisitCopay).HasPrecision(18, 2);
        builder.Property(x => x.AnnualCap).HasPrecision(18, 2);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<InsurancePayer>().WithMany().HasForeignKey(x => x.PayerId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Coverage).WithOne().HasForeignKey(c => c.PlanId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Coverage).HasField("_coverage").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(x => x.Code).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => x.PayerId);
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class PayerPlanCoverageConfiguration : IEntityTypeConfiguration<PayerPlanCoverage>
{
    public void Configure(EntityTypeBuilder<PayerPlanCoverage> builder)
    {
        builder.ToTable("PayerPlanCoverages", "billing");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Category).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.CoveragePercent).HasPrecision(5, 2);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasIndex(x => new { x.PlanId, x.Category }).IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class PatientInsuranceConfiguration : IEntityTypeConfiguration<PatientInsurance>
{
    public void Configure(EntityTypeBuilder<PatientInsurance> builder)
    {
        builder.ToTable("PatientInsurances", "billing");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.MemberNumber).IsRequired().HasMaxLength(PatientInsurance.MaxMemberNumberLength);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PayerPlan>().WithMany().HasForeignKey(x => x.PlanId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InsurancePayer>().WithMany().HasForeignKey(x => x.PayerId).OnDelete(DeleteBehavior.Restrict);

        // One active policy per patient: the split must know whom to bill.
        builder.HasIndex(x => x.PatientId)
            .IsUnique()
            .HasDatabaseName("IX_PatientInsurances_ActivePerPatient")
            .HasFilter("\"IsActive\" = true AND \"IsDeleted\" = false");
        builder.HasIndex(x => x.PlanId);
        builder.HasIndex(x => x.PayerId);
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class InsuranceClaimBatchConfiguration : IEntityTypeConfiguration<InsuranceClaimBatch>
{
    public void Configure(EntityTypeBuilder<InsuranceClaimBatch> builder)
    {
        builder.ToTable("InsuranceClaimBatches", "billing");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Number).IsRequired().HasMaxLength(InsuranceClaimBatch.MaxNumberLength);
        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.ClaimedAmount).HasPrecision(18, 2);
        builder.Property(x => x.RejectedAmount).HasPrecision(18, 2);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<InsurancePayer>().WithMany().HasForeignKey(x => x.PayerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SalesInvoice>().WithMany().HasForeignKey(x => x.SalesInvoiceId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.Number).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => new { x.PayerId, x.Status });
        builder.HasIndex(x => x.SalesInvoiceId);
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
