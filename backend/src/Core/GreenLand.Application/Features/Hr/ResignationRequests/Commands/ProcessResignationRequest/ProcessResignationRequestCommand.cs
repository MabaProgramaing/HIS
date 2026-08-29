using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.ResignationRequests.Commands.ProcessResignationRequest;

/// <summary>The step that actually opens the employee's real <c>OffboardingCase</c> -- only callable once
/// HR has acknowledged the request, mirroring <c>CreateOffboardingCaseCommandHandler</c>'s own guard
/// rejecting a duplicate open case.</summary>
public sealed record ProcessResignationRequestCommand(Guid Id) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:offboarding:write";

    public string EntityName => "ResignationRequest";

    public string? EntityId => Id.ToString();
}
