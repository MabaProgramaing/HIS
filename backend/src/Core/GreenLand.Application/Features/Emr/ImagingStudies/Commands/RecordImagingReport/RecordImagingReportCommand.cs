using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.ImagingStudies.Commands.RecordImagingReport;

public sealed record RecordImagingReportCommand(Guid Id, string Report, string? Impression, string? Findings) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:imaging:write";
}
