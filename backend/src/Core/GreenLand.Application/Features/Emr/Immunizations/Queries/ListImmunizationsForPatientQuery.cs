using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Immunizations.DTOs;

namespace GreenLand.Application.Features.Emr.Immunizations.Queries;

public sealed record ListImmunizationsForPatientQuery(Guid PatientId)
    : IQuery<Result<IReadOnlyList<ImmunizationDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:immunizations:read";
}
