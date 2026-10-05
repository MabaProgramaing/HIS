using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.Immunizations.Commands.RecordImmunization;

public sealed record RecordImmunizationCommand(
    Guid PatientId,
    string? VaccineName,
    DateTimeOffset AdministeredAt,
    Guid? VaccineItemId = null,
    int? DoseNumber = null,
    string? Dose = null,
    Guid? RouteItemId = null,
    string? Route = null,
    string? Site = null,
    string? Manufacturer = null,
    string? BatchNumber = null,
    DateOnly? NextDoseDueOn = null,
    string? Notes = null,
    decimal? DoseValue = null,
    Guid? DoseUnitItemId = null,
    Guid? SiteItemId = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:immunizations:write";
}
