using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Requisitions.Commands.CreateRequisition;

/// <summary><paramref name="RequisitionNumber"/> is optional (spec §129 "Numbering Sequences") -- when
/// null/empty, <see cref="CreateRequisitionCommandHandler"/> auto-generates one via
/// <see cref="NumberingSequences.NumberingSequenceResolver"/> scoped to the target position's facility
/// (falling back to a company-wide sequence). Supplying an explicit value is used as-is.</summary>
public sealed record CreateRequisitionCommand(
    string? RequisitionNumber,
    Guid PositionId,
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
    RecruitmentChannel RecruitmentChannel) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:requisitions:write";
}
