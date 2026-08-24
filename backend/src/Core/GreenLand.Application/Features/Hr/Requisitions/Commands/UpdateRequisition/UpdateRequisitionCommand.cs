using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Requisitions.Commands.UpdateRequisition;

public sealed record UpdateRequisitionCommand(
    Guid Id,
    RequisitionType RequisitionType,
    Guid? ReplacementEmployeeId,
    int VacancyCount,
    string Justification,
    decimal? Budget,
    decimal? ExpectedSalaryMin,
    decimal? ExpectedSalaryMax,
    Guid HiringManagerId,
    Guid? RecruiterId,
    RequisitionPriority Priority,
    DateOnly? RequiredHireDate,
    RecruitmentChannel RecruitmentChannel) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:requisitions:write";
}
