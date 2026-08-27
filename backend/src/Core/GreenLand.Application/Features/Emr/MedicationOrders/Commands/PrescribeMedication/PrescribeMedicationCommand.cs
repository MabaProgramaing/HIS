using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.MedicationOrders.Commands.PrescribeMedication;

public sealed record PrescribeMedicationCommand(
    Guid PatientId,
    Guid EncounterId,
    string? MedicationName,
    string Dose,
    MedicationRoute Route,
    string Frequency,
    DateOnly StartDate,
    MedicationSource Source,
    string? GenericName,
    string? Brand,
    string? Strength,
    string? Duration,
    string? Timing,
    DateOnly? EndDate,
    string? Indication,
    string? Instructions,
    Guid? MedicationDefinitionId = null,
    decimal? DoseValue = null,
    Guid? DoseUnitItemId = null,
    Guid? FrequencyItemId = null,
    int? DurationDays = null,
    Guid? IndicationDiagnosisId = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:medications:write";
}
