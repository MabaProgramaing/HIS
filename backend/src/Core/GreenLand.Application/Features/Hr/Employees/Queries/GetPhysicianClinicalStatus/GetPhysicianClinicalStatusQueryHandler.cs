using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;

namespace GreenLand.Application.Features.Hr.Employees.Queries.GetPhysicianClinicalStatus;

public sealed class GetPhysicianClinicalStatusQueryHandler(IPhysicianClinicalStatusProvider physicianClinicalStatusProvider)
    : IRequestHandler<GetPhysicianClinicalStatusQuery, Result<PhysicianClinicalStatusDto>>
{
    public async Task<Result<PhysicianClinicalStatusDto>> Handle(GetPhysicianClinicalStatusQuery request, CancellationToken cancellationToken)
    {
        var status = await physicianClinicalStatusProvider.GetAsync(request.EmployeeId, cancellationToken);

        if (status is null)
            return Result.Failure<PhysicianClinicalStatusDto>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        var privileges = status.Privileges
            .Select(p => new PhysicianPrivilegeStatusDto(
                p.PrivilegeHistoryId, p.ClinicalPrivilegeId, p.ClinicalPrivilegeName, p.Specialty, p.Status, p.EffectiveFrom, p.EffectiveTo))
            .ToList();

        var dto = new PhysicianClinicalStatusDto(
            status.EmployeeId, status.EmployeeName, status.EmploymentStatus, status.IsActive, status.Specialties, privileges);

        return Result.Success(dto);
    }
}
