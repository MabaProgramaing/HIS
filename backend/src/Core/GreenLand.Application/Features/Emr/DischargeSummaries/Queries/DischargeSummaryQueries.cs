using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.DischargeSummaries.DTOs;

namespace GreenLand.Application.Features.Emr.DischargeSummaries.Queries;

public sealed record ListDischargeSummariesForPatientQuery(Guid PatientId)
    : IQuery<Result<IReadOnlyList<DischargeSummaryDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:discharge:read";
}

public sealed record GetDischargeSummaryQuery(Guid Id)
    : IQuery<Result<DischargeSummaryDto>>, IRequirePermission
{
    public string PermissionCode => "emr:discharge:read";
}
