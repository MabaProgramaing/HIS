using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.Patients.Commands.SetPatientStatus;

public sealed record MarkPatientDeceasedCommand(Guid PatientId, DateTimeOffset DeceasedAt) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:patients:write";
}

public sealed record SetPatientVipCommand(Guid PatientId, bool IsVip) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:patients:write";
}
