using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.Vitals.Commands.CorrectVitalSigns;

/// <summary>
/// Corrects a recorded reading the only way a signed observation is corrected: the original is marked
/// entered in error with a coded reason, and a new reading with the corrected values replaces it (same visit,
/// same observation time). Both rows stay in the chart. Replaces the old in-place update, which overwrote the
/// observation with no trace.
/// </summary>
public sealed record CorrectVitalSignsCommand(
    Guid Id,
    Guid ReasonItemId,
    decimal? TemperatureCelsius,
    int? SystolicBloodPressure,
    int? DiastolicBloodPressure,
    int? HeartRate,
    int? RespiratoryRate,
    decimal? OxygenSaturation,
    decimal? WeightKg,
    decimal? HeightCm,
    int? PainScore,
    decimal? BloodGlucose,
    string? ConsciousnessScore,
    string? Notes,
    Guid? ConsciousnessLevelItemId = null,
    bool? IsOnSupplementalOxygen = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:vitals:write";
}

/// <summary>Withdraws a reading that should never have been recorded (wrong patient, duplicate) without replacing it.</summary>
public sealed record MarkVitalSignsEnteredInErrorCommand(Guid Id, Guid ReasonItemId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:vitals:write";
}
