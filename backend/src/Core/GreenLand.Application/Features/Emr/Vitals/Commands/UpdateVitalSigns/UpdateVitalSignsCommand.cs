using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.Vitals.Commands.UpdateVitalSigns;

public sealed record UpdateVitalSignsCommand(
    Guid Id,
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
    bool? IsOnSupplementalOxygen = null) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:vitals:write";
}
