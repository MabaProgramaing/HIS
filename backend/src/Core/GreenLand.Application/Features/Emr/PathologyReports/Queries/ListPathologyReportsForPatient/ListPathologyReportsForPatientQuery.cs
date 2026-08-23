using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.PathologyReports.DTOs;

namespace GreenLand.Application.Features.Emr.PathologyReports.Queries.ListPathologyReportsForPatient;

public sealed record ListPathologyReportsForPatientQuery(Guid PatientId) : IQuery<Result<IReadOnlyList<PathologyReportSummaryDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:pathology:read";
}
