using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.GrievanceManagement.Commands.AddGrievanceInvestigationNote;

public sealed record AddGrievanceInvestigationNoteCommand(Guid GrievanceId, string Note, string RecordedBy)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:grievances:write";
}
