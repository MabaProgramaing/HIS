using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class BillableServiceConfiguration : IEntityTypeConfiguration<BillableService>
{
    public void Configure(EntityTypeBuilder<BillableService> builder)
    {
        builder.ToTable("BillableServices", "billing");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).IsRequired().HasMaxLength(BillableService.MaxCodeLength);
        builder.Property(x => x.NameEn).IsRequired().HasMaxLength(BillableService.MaxNameLength);
        builder.Property(x => x.NameAr).HasMaxLength(BillableService.MaxNameLength);
        builder.Property(x => x.Category).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Price).HasPrecision(18, 2);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.DepartmentItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>().WithMany().HasForeignKey(x => x.RevenueAccountId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.Code).IsUnique().HasFilter("\"IsDeleted\" = false");

        // One active consultation fee per department: the visit charge must be unambiguous.
        builder.HasIndex(x => x.DepartmentItemId)
            .IsUnique()
            .HasDatabaseName("IX_BillableServices_ActiveConsultationPerDepartment")
            .HasFilter("\"DepartmentItemId\" IS NOT NULL AND \"IsActive\" = true AND \"IsDeleted\" = false");

        // One active service per orderable: an order's charge must be unambiguous.
        builder.HasOne<LabTestDefinition>().WithMany().HasForeignKey(x => x.LabTestDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<RadiologyStudyDefinition>().WithMany().HasForeignKey(x => x.RadiologyStudyDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProcedureDefinition>().WithMany().HasForeignKey(x => x.ProcedureDefinitionId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.LabTestDefinitionId)
            .IsUnique()
            .HasDatabaseName("IX_BillableServices_ActivePerLabTest")
            .HasFilter("\"LabTestDefinitionId\" IS NOT NULL AND \"IsActive\" = true AND \"IsDeleted\" = false");
        builder.HasIndex(x => x.RadiologyStudyDefinitionId)
            .IsUnique()
            .HasDatabaseName("IX_BillableServices_ActivePerImagingStudy")
            .HasFilter("\"RadiologyStudyDefinitionId\" IS NOT NULL AND \"IsActive\" = true AND \"IsDeleted\" = false");
        builder.HasIndex(x => x.ProcedureDefinitionId)
            .IsUnique()
            .HasDatabaseName("IX_BillableServices_ActivePerProcedure")
            .HasFilter("\"ProcedureDefinitionId\" IS NOT NULL AND \"IsActive\" = true AND \"IsDeleted\" = false");

        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class PatientChargeConfiguration : IEntityTypeConfiguration<PatientCharge>
{
    public void Configure(EntityTypeBuilder<PatientCharge> builder)
    {
        builder.ToTable("PatientCharges", "billing");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Category).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.Description).IsRequired().HasMaxLength(PatientCharge.MaxDescriptionLength);
        builder.Property(x => x.Quantity).HasPrecision(18, 3);
        builder.Property(x => x.UnitPrice).HasPrecision(18, 2);
        // Sentinel true: an unpriced (false) charge is always written; the default only backfills existing rows.
        builder.Property(x => x.IsPriced).HasDefaultValue(true).HasSentinel(true);
        builder.Property(x => x.OriginalQuantity).HasPrecision(18, 3);
        builder.Property(x => x.CreditDueQuantity).HasPrecision(18, 3);
        builder.Property(x => x.CreditedQuantity).HasPrecision(18, 3);
        builder.Property(x => x.SourceKey).HasMaxLength(120);
        builder.Property(x => x.VoidReason).HasMaxLength(PatientCharge.MaxReasonLength);
        builder.Property(x => x.InsurerShare).HasPrecision(18, 2);
        builder.Property(x => x.CopayAmount).HasPrecision(18, 2);
        builder.Property(x => x.ApprovalNumber).HasMaxLength(PatientCharge.MaxApprovalNumberLength);
        builder.Property(x => x.ClaimRejectedAmount).HasPrecision(18, 2);
        builder.Property(x => x.ClaimRejectionReason).HasMaxLength(PatientCharge.MaxReasonLength);
        builder.Ignore(x => x.PatientShare);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();
        builder.Ignore(x => x.Amount);

        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Encounter>().WithMany().HasForeignKey(x => x.EncounterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Appointment>().WithMany().HasForeignKey(x => x.AppointmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalOrder>().WithMany().HasForeignKey(x => x.ClinicalOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<BillableService>().WithMany().HasForeignKey(x => x.BillableServiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Item>().WithMany().HasForeignKey(x => x.InventoryItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SalesInvoice>().WithMany().HasForeignKey(x => x.SalesInvoiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CustomerCreditNote>().WithMany().HasForeignKey(x => x.CreditNoteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.VoidReasonItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PatientInsurance>().WithMany().HasForeignKey(x => x.PatientInsuranceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InsurancePayer>().WithMany().HasForeignKey(x => x.InsurancePayerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InsuranceClaimBatch>().WithMany().HasForeignKey(x => x.ClaimBatchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.ClaimRejectionReasonItemId).OnDelete(DeleteBehavior.Restrict);

        // The idempotency guard: an automatic charge is captured once, however often it is attempted.
        builder.HasIndex(x => x.SourceKey).IsUnique().HasFilter("\"SourceKey\" IS NOT NULL AND \"IsDeleted\" = false");

        builder.HasIndex(x => new { x.PatientId, x.Status });
        builder.HasIndex(x => x.EncounterId);
        builder.HasIndex(x => x.AppointmentId);
        builder.HasIndex(x => x.ClinicalOrderId);
        builder.HasIndex(x => x.SalesInvoiceId);
        builder.HasIndex(x => x.InventoryItemId);
        builder.HasIndex(x => x.CreditNoteId);
        builder.HasIndex(x => x.PatientInsuranceId);
        builder.HasIndex(x => new { x.InsurancePayerId, x.ClaimBatchId });
        builder.HasIndex(x => x.ClaimBatchId);
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class PatientChargePolicyConfiguration : IEntityTypeConfiguration<PatientChargePolicy>
{
    public void Configure(EntityTypeBuilder<PatientChargePolicy> builder)
    {
        builder.ToTable("PatientChargePolicies", "billing");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<PriceList>().WithMany().HasForeignKey(x => x.DefaultPriceListId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<TaxCode>().WithMany().HasForeignKey(x => x.DefaultTaxCodeId).OnDelete(DeleteBehavior.Restrict);
    }
}
