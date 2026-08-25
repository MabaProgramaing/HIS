using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Vaccination.Commands.CreateVaccinationRecord;

public sealed record CreateVaccinationRecordCommand(
    Guid EmployeeId,
    string VaccineName,
    int DoseNumber,
    DateOnly DateAdministered,
    string? AdministeredBy,
    string? BatchLotNumber,
    DateOnly? BoosterDueDate,
    string? Notes) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:vaccinations:write";
}
