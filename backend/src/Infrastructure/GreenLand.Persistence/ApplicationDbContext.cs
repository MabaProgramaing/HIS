using System.Reflection;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Persistence;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : DbContext(options), IApplicationDbContext
{
    public DbSet<AppUser> AppUsers => Set<AppUser>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<Role> Roles => Set<Role>();

    public DbSet<Permission> Permissions => Set<Permission>();

    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    public DbSet<MfaRecoveryCode> MfaRecoveryCodes => Set<MfaRecoveryCode>();

    public DbSet<WebAuthnCredential> WebAuthnCredentials => Set<WebAuthnCredential>();

    public DbSet<Session> Sessions => Set<Session>();

    public DbSet<Item> Items => Set<Item>();

    public DbSet<ItemCategory> ItemCategories => Set<ItemCategory>();

    public DbSet<UnitOfMeasure> UnitsOfMeasure => Set<UnitOfMeasure>();

    public DbSet<Warehouse> Warehouses => Set<Warehouse>();

    public DbSet<WarehouseLocation> WarehouseLocations => Set<WarehouseLocation>();

    public DbSet<InventoryTransaction> InventoryTransactions => Set<InventoryTransaction>();

    public DbSet<Supplier> Suppliers => Set<Supplier>();

    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();

    public DbSet<PurchaseOrderLine> PurchaseOrderLines => Set<PurchaseOrderLine>();

    public DbSet<GoodsReceipt> GoodsReceipts => Set<GoodsReceipt>();

    public DbSet<GoodsReceiptLine> GoodsReceiptLines => Set<GoodsReceiptLine>();

    public DbSet<Patient> Patients => Set<Patient>();

    public DbSet<Encounter> Encounters => Set<Encounter>();

    public DbSet<Problem> Problems => Set<Problem>();

    public DbSet<Diagnosis> Diagnoses => Set<Diagnosis>();

    public DbSet<PastMedicalHistoryEntry> PastMedicalHistoryEntries => Set<PastMedicalHistoryEntry>();

    public DbSet<FamilyHistoryEntry> FamilyHistoryEntries => Set<FamilyHistoryEntry>();

    public DbSet<SocialHistoryEntry> SocialHistoryEntries => Set<SocialHistoryEntry>();

    public DbSet<ClinicalTimelineEvent> ClinicalTimelineEvents => Set<ClinicalTimelineEvent>();

    public DbSet<Organization> Organizations => Set<Organization>();

    public DbSet<Facility> Facilities => Set<Facility>();

    public DbSet<OrgUnit> OrgUnits => Set<OrgUnit>();

    public DbSet<CostCenter> CostCenters => Set<CostCenter>();

    public DbSet<JobFamily> JobFamilies => Set<JobFamily>();

    public DbSet<JobGrade> JobGrades => Set<JobGrade>();

    public DbSet<Job> Jobs => Set<Job>();

    public DbSet<WorkforceEstablishment> WorkforceEstablishments => Set<WorkforceEstablishment>();

    public DbSet<Position> Positions => Set<Position>();

    public DbSet<Employee> Employees => Set<Employee>();

    public DbSet<EmploymentAssignment> EmploymentAssignments => Set<EmploymentAssignment>();

    public DbSet<EmploymentContract> EmploymentContracts => Set<EmploymentContract>();

    public DbSet<OnboardingTemplate> OnboardingTemplates => Set<OnboardingTemplate>();

    public DbSet<OnboardingTemplateTask> OnboardingTemplateTasks => Set<OnboardingTemplateTask>();

    public DbSet<OnboardingInstance> OnboardingInstances => Set<OnboardingInstance>();

    public DbSet<OnboardingTaskInstance> OnboardingTaskInstances => Set<OnboardingTaskInstance>();

    public DbSet<ProbationRecord> ProbationRecords => Set<ProbationRecord>();

    public DbSet<ProbationReview> ProbationReviews => Set<ProbationReview>();

    public DbSet<EmployeeDocument> EmployeeDocuments => Set<EmployeeDocument>();

    public DbSet<LetterTemplate> LetterTemplates => Set<LetterTemplate>();

    public DbSet<GeneratedLetter> GeneratedLetters => Set<GeneratedLetter>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (!typeof(AuditableEntity).IsAssignableFrom(entityType.ClrType))
                continue;

            modelBuilder.Entity(entityType.ClrType)
                .HasQueryFilter(SoftDeleteFilterFactory.Build(entityType.ClrType));
        }
    }

    async Task<int> IApplicationDbContext.SaveChangesAsync(CancellationToken cancellationToken) =>
        await base.SaveChangesAsync(cancellationToken);
}
