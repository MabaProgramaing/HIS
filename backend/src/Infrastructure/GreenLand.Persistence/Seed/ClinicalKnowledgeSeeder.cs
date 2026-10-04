using GreenLand.Domain.Entities.Emr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Persistence.Seed;

/// <summary>
/// Seeds the one piece of clinical safety knowledge that is a single, universally-adopted published
/// standard with an exact numeric table and no room for interpretation: the NEWS2 early-warning
/// bands (Royal College of Physicians, 2017).
///
/// Everything else the decision-support engine can check — drug interactions, allergy
/// cross-reactivity, dose ceilings — stays deliberately empty, on the principle that the software
/// must not invent clinical knowledge. Those three are not single published tables a system can
/// load verbatim; turning "penicillin cross-reacts with cephalosporins" into a specific severity, an
/// effect description and management advice is an editorial, clinical-judgment act, and doing that
/// without a licensed drug database or the hospital's own clinical governance behind it is exactly
/// the kind of unsourced authorship the architecture's `Source` field exists to prevent. A hospital
/// loads that content itself through the decision-support import endpoint once it has one of those
/// two things.
///
/// Idempotent: a band is matched on (parameter, min, max, text), so re-running adds nothing and a
/// hospital's own edits and deactivations survive.
/// </summary>
public static class ClinicalKnowledgeSeeder
{
    private const string News2Source = "Royal College of Physicians, National Early Warning Score (NEWS) 2, 2017";

    public static async Task SeedAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken = default)
    {
        if (await dbContext.EarlyWarningBands.AsNoTracking().AnyAsync(b => b.IsActive, cancellationToken))
            return;

        // (parameter, min, max, text, points). Ranges are inclusive and, per parameter, contiguous
        // and exhaustive — a gap would leave a real observation unscored while the total still
        // looked complete.
        var bands = new (EarlyWarningParameter Parameter, decimal? Min, decimal? Max, string? Text, int Points)[]
        {
            (EarlyWarningParameter.RespiratoryRate, null, 8, null, 3),
            (EarlyWarningParameter.RespiratoryRate, 9, 11, null, 1),
            (EarlyWarningParameter.RespiratoryRate, 12, 20, null, 0),
            (EarlyWarningParameter.RespiratoryRate, 21, 24, null, 2),
            (EarlyWarningParameter.RespiratoryRate, 25, null, null, 3),

            // NEWS2 Scale 1 — the scale for patients without hypercapnic respiratory failure. A
            // hospital that uses Scale 2 for its COPD patients replaces these through the import.
            (EarlyWarningParameter.OxygenSaturation, null, 91, null, 3),
            (EarlyWarningParameter.OxygenSaturation, 92, 93, null, 2),
            (EarlyWarningParameter.OxygenSaturation, 94, 95, null, 1),
            (EarlyWarningParameter.OxygenSaturation, 96, null, null, 0),

            (EarlyWarningParameter.SupplementalOxygen, null, null, "Air", 0),
            (EarlyWarningParameter.SupplementalOxygen, null, null, "Oxygen", 2),

            (EarlyWarningParameter.SystolicBloodPressure, null, 90, null, 3),
            (EarlyWarningParameter.SystolicBloodPressure, 91, 100, null, 2),
            (EarlyWarningParameter.SystolicBloodPressure, 101, 110, null, 1),
            (EarlyWarningParameter.SystolicBloodPressure, 111, 219, null, 0),
            (EarlyWarningParameter.SystolicBloodPressure, 220, null, null, 3),

            (EarlyWarningParameter.HeartRate, null, 40, null, 3),
            (EarlyWarningParameter.HeartRate, 41, 50, null, 1),
            (EarlyWarningParameter.HeartRate, 51, 90, null, 0),
            (EarlyWarningParameter.HeartRate, 91, 110, null, 1),
            (EarlyWarningParameter.HeartRate, 111, 130, null, 2),
            (EarlyWarningParameter.HeartRate, 131, null, null, 3),

            (EarlyWarningParameter.TemperatureCelsius, null, 35.0m, null, 3),
            (EarlyWarningParameter.TemperatureCelsius, 35.1m, 36.0m, null, 1),
            (EarlyWarningParameter.TemperatureCelsius, 36.1m, 38.0m, null, 0),
            (EarlyWarningParameter.TemperatureCelsius, 38.1m, 39.0m, null, 1),
            (EarlyWarningParameter.TemperatureCelsius, 39.1m, null, null, 2),

            // Matched against the ACVPU labels in the consciousness-level catalog.
            (EarlyWarningParameter.Consciousness, null, null, "Alert", 0),
            (EarlyWarningParameter.Consciousness, null, null, "New confusion or delirium", 3),
            (EarlyWarningParameter.Consciousness, null, null, "Responds to voice", 3),
            (EarlyWarningParameter.Consciousness, null, null, "Responds to pain", 3),
            (EarlyWarningParameter.Consciousness, null, null, "Unresponsive", 3),
        };

        foreach (var (parameter, min, max, text, points) in bands)
            dbContext.EarlyWarningBands.Add(EarlyWarningBand.Create(parameter, min, max, text, points, News2Source));

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
