using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Persistence.Seed;

/// <summary>
/// A fresh install can print a dispense label. The pharmacy label endpoint renders against a
/// <see cref="LabelTemplate"/> of purpose <see cref="LabelPurpose.PatientLabel"/> -- the kind that
/// "attaches to a patient-specific dispense" -- and until HIS-053 nothing seeded one, so the first
/// print would have failed with "no template". Two common thermal sizes: 62 x 29 mm (the default;
/// one line of everything) and 100 x 50 mm (room for the instruction and the markers). Reference
/// data, not demo data: runs in every environment, and only when no active patient-label template
/// exists -- a hospital that made its own keeps it.
/// </summary>
public static class PharmacyLabelTemplateSeeder
{
    public const string DefaultCode = "PH-DISP-62X29";

    public const string LargeCode = "PH-DISP-100X50";

    public static async Task SeedAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken = default)
    {
        var any = await dbContext.LabelTemplates
            .IgnoreQueryFilters()
            .AnyAsync(t => t.Purpose == LabelPurpose.PatientLabel, cancellationToken);

        if (any)
            return;

        var small = LabelTemplate.Create(
            DefaultCode, "Dispense label 62 × 29 mm", LabelPurpose.PatientLabel, LabelSymbology.Gs1DataMatrix, 62m, 29m,
            arabicName: "ملصق صرف 62 × 29 مم",
            includeItemName: true, includeLotNumber: true, includeExpiryDate: true, includeQuantity: true);
        small.MarkDefault();

        var large = LabelTemplate.Create(
            LargeCode, "Dispense label 100 × 50 mm", LabelPurpose.PatientLabel, LabelSymbology.Gs1DataMatrix, 100m, 50m,
            arabicName: "ملصق صرف 100 × 50 مم",
            includeItemName: true, includeLotNumber: true, includeExpiryDate: true, includeQuantity: true);

        dbContext.LabelTemplates.AddRange(small, large);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
