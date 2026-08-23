using GreenLand.Domain.Entities.Emr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Persistence.Seed;

/// <summary>
/// Idempotent, runs on every startup alongside IdentitySeeder for the same reason (nothing in the
/// deploy pipeline seeds any other way). Seeds a starter AnatomicalStructure catalog — the spec §13
/// example list is not exhaustive, and neither is this; expand by adding entries here, the same way
/// IdentitySeeder's permission catalog grows.
/// </summary>
public static class AnatomicalStructureSeeder
{
    private static readonly (string Code, string DisplayName, AnatomicalSystem System, AnatomicalRegion Region, bool SupportsLaterality)[] Catalog =
    [
        ("head", "Head", AnatomicalSystem.Other, AnatomicalRegion.Head, false),
        ("brain", "Brain", AnatomicalSystem.Nervous, AnatomicalRegion.Head, false),
        ("eye", "Eye", AnatomicalSystem.Sensory, AnatomicalRegion.Head, true),
        ("ear", "Ear", AnatomicalSystem.Sensory, AnatomicalRegion.Head, true),
        ("nose", "Nose", AnatomicalSystem.Sensory, AnatomicalRegion.Head, false),
        ("jaw", "Jaw", AnatomicalSystem.Musculoskeletal, AnatomicalRegion.Head, false),
        ("neck", "Neck", AnatomicalSystem.Musculoskeletal, AnatomicalRegion.Neck, false),
        ("shoulder", "Shoulder", AnatomicalSystem.Musculoskeletal, AnatomicalRegion.UpperLimb, true),
        ("arm", "Arm", AnatomicalSystem.Musculoskeletal, AnatomicalRegion.UpperLimb, true),
        ("elbow", "Elbow", AnatomicalSystem.Musculoskeletal, AnatomicalRegion.UpperLimb, true),
        ("wrist", "Wrist", AnatomicalSystem.Musculoskeletal, AnatomicalRegion.UpperLimb, true),
        ("hand", "Hand", AnatomicalSystem.Musculoskeletal, AnatomicalRegion.UpperLimb, true),
        ("finger", "Finger", AnatomicalSystem.Musculoskeletal, AnatomicalRegion.UpperLimb, true),
        ("chest", "Chest", AnatomicalSystem.Other, AnatomicalRegion.Chest, false),
        ("heart", "Heart", AnatomicalSystem.Cardiovascular, AnatomicalRegion.Chest, false),
        ("lung", "Lung", AnatomicalSystem.Respiratory, AnatomicalRegion.Chest, true),
        ("abdomen", "Abdomen", AnatomicalSystem.Digestive, AnatomicalRegion.Abdomen, false),
        ("liver", "Liver", AnatomicalSystem.Digestive, AnatomicalRegion.Abdomen, false),
        ("gallbladder", "Gallbladder", AnatomicalSystem.Digestive, AnatomicalRegion.Abdomen, false),
        ("pancreas", "Pancreas", AnatomicalSystem.Digestive, AnatomicalRegion.Abdomen, false),
        ("spleen", "Spleen", AnatomicalSystem.Lymphatic, AnatomicalRegion.Abdomen, false),
        ("kidney", "Kidney", AnatomicalSystem.Urinary, AnatomicalRegion.Abdomen, true),
        ("stomach", "Stomach", AnatomicalSystem.Digestive, AnatomicalRegion.Abdomen, false),
        ("intestine", "Intestine", AnatomicalSystem.Digestive, AnatomicalRegion.Abdomen, false),
        ("pelvis", "Pelvis", AnatomicalSystem.Musculoskeletal, AnatomicalRegion.Pelvis, false),
        ("spine", "Spine", AnatomicalSystem.Musculoskeletal, AnatomicalRegion.Spine, false),
        ("hip", "Hip", AnatomicalSystem.Musculoskeletal, AnatomicalRegion.LowerLimb, true),
        ("thigh", "Thigh", AnatomicalSystem.Musculoskeletal, AnatomicalRegion.LowerLimb, true),
        ("knee", "Knee", AnatomicalSystem.Musculoskeletal, AnatomicalRegion.LowerLimb, true),
        ("leg", "Leg", AnatomicalSystem.Musculoskeletal, AnatomicalRegion.LowerLimb, true),
        ("ankle", "Ankle", AnatomicalSystem.Musculoskeletal, AnatomicalRegion.LowerLimb, true),
        ("foot", "Foot", AnatomicalSystem.Musculoskeletal, AnatomicalRegion.LowerLimb, true),
        ("skin", "Skin", AnatomicalSystem.Integumentary, AnatomicalRegion.Whole, false),
    ];

    public static async Task SeedAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken = default)
    {
        var existingCodes = await dbContext.AnatomicalStructures.Select(s => s.Code).ToListAsync(cancellationToken);

        var missing = Catalog
            .Where(s => !existingCodes.Contains(s.Code))
            .Select(s => AnatomicalStructure.Create(s.Code, s.DisplayName, s.System, s.Region, s.SupportsLaterality))
            .ToList();

        if (missing.Count == 0)
            return;

        dbContext.AnatomicalStructures.AddRange(missing);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
