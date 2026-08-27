using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.Adt.Commands.TransferAdmission;

/// <summary>
/// Location transfer (new bed) or clinical-responsibility transfer (new provider) — exactly one
/// of <see cref="ToBedId"/> / <see cref="ToProviderId"/> must be set.
/// </summary>
public sealed record TransferAdmissionCommand(
    Guid AdmissionId,
    Guid? ToBedId = null,
    Guid? ToProviderId = null,
    bool IsIcuTransfer = false,
    Guid? ReasonItemId = null,
    string? Reason = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:adt:write";
}
