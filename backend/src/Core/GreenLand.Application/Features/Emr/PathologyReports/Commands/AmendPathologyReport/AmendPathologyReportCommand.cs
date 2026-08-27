using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.PathologyReports.Commands.AmendPathologyReport;

public sealed record AmendPathologyReportCommand(Guid PathologyReportId, string AmendedText, string Reason) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:pathology:write";
}
