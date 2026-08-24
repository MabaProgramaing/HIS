using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.PathologyReports.Commands.FinalizePathologyReport;

public sealed record FinalizePathologyReportCommand(Guid Id, string Diagnosis, string? FinalInterpretation) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:pathology:write";
}
