using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.PathologyReports.Commands.RecordPathologyReport;

public sealed record RecordPathologyReportCommand(
    Guid PatientId,
    string SpecimenDescription,
    Guid? ClinicalOrderId,
    DateTimeOffset? CollectedAt,
    string? GrossDescription,
    string? MicroscopicDescription) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:pathology:write";
}
