using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.Vitals.Commands.RecordVitalSigns;

public sealed record RecordVitalSignsCommand(
    Guid PatientId,
    Guid EncounterId,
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
