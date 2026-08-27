using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PolicyDocuments.Commands.SetPolicyDocumentActive;

public sealed record SetPolicyDocumentActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:policy-documents:write";
}
