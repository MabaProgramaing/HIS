using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Commands.RecordExposureAssessment;

public sealed record RecordExposureAssessmentCommand(Guid Id, string? AssessmentNotes, bool ProphylaxisGiven, string? ProphylaxisDetails)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:exposure-incidents:write";
}
