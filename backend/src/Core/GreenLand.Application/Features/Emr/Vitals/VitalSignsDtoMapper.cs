using GreenLand.Application.Features.Emr.Vitals.DTOs;

namespace GreenLand.Application.Features.Emr.Vitals;

/// <summary>
/// Maps a VitalSigns entity to its DTO, computing BMI and simple adult reference-range abnormal
/// flags at read time. These are fixed, non-clinical-rule-engine threshold comparisons -- a real
/// rule engine (age/condition-adjusted, acknowledgement/override workflow) is Phase 17 Clinical
/// Decision Support, deliberately deferred (see PHASE_6 blueprint §1).
/// </summary>
public static class VitalSignsDtoMapper
{
    public static VitalSignsDto ToDto(GreenLand.Domain.Entities.Emr.VitalSigns vitalSigns)
    {
        var bmi = ComputeBmi(vitalSigns.WeightKg, vitalSigns.HeightCm);

        return new VitalSignsDto(
            vitalSigns.Id,
            vitalSigns.PatientId,
            vitalSigns.EncounterId,
            vitalSigns.RecordedAt,
            vitalSigns.TemperatureCelsius,
            vitalSigns.SystolicBloodPressure,
            vitalSigns.DiastolicBloodPressure,
            vitalSigns.HeartRate,
            vitalSigns.RespiratoryRate,
            vitalSigns.OxygenSaturation,
            vitalSigns.WeightKg,
            vitalSigns.HeightCm,
            bmi,
            vitalSigns.PainScore,
            vitalSigns.BloodGlucose,
            vitalSigns.ConsciousnessScore,
            vitalSigns.Notes,
            vitalSigns.RecordedBy,
            ComputeAbnormalFlags(vitalSigns, bmi),
            vitalSigns.ConsciousnessLevelItemId,
            RecordedByName: null,
            IsOnSupplementalOxygen: vitalSigns.IsOnSupplementalOxygen,
            CorrectsVitalSignsId: vitalSigns.CorrectsVitalSignsId,
            EnteredInErrorAt: vitalSigns.EnteredInErrorAt,
            EnteredInErrorReason: vitalSigns.EnteredInErrorReason);
    }

    private static decimal? ComputeBmi(decimal? weightKg, decimal? heightCm)
    {
        if (weightKg is null || heightCm is null || heightCm == 0)
            return null;

        var heightMeters = heightCm.Value / 100m;
        return Math.Round(weightKg.Value / (heightMeters * heightMeters), 1);
    }

    private static IReadOnlyList<string> ComputeAbnormalFlags(GreenLand.Domain.Entities.Emr.VitalSigns vitalSigns, decimal? bmi)
    {
        var flags = new List<string>();

        if (vitalSigns.TemperatureCelsius is { } temperature && (temperature < 36.1m || temperature > 37.8m))
            flags.Add("Abnormal Temperature");

        if (vitalSigns.SystolicBloodPressure is { } systolic && (systolic < 90 || systolic > 140))
            flags.Add("Abnormal Systolic BP");

        if (vitalSigns.DiastolicBloodPressure is { } diastolic && (diastolic < 60 || diastolic > 90))
            flags.Add("Abnormal Diastolic BP");

        if (vitalSigns.HeartRate is { } heartRate && (heartRate < 60 || heartRate > 100))
            flags.Add("Abnormal Heart Rate");

        if (vitalSigns.RespiratoryRate is { } respiratoryRate && (respiratoryRate < 12 || respiratoryRate > 20))
            flags.Add("Abnormal Respiratory Rate");

        if (vitalSigns.OxygenSaturation is { } spO2 && spO2 < 95m)
            flags.Add("Low Oxygen Saturation");

        if (vitalSigns.PainScore is { } painScore && painScore >= 7)
            flags.Add("Severe Pain");

        if (bmi is { } bmiValue && (bmiValue < 18.5m || bmiValue >= 30m))
            flags.Add("Abnormal BMI");

        return flags;
    }
}
