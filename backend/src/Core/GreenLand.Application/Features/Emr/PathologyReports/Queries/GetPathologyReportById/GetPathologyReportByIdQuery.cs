using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.PathologyReports.DTOs;

namespace GreenLand.Application.Features.Emr.PathologyReports.Queries.GetPathologyReportById;

public sealed record GetPathologyReportByIdQuery(Guid Id) : IQuery<Result<PathologyReportDto>>, IRequirePermission
{
    public string PermissionCode => "emr:pathology:read";
}
