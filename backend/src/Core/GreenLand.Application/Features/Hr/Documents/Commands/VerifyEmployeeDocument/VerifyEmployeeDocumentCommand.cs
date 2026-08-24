using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Documents.Commands.VerifyEmployeeDocument;

public sealed record VerifyEmployeeDocumentCommand(Guid Id, DocumentVerificationStatus Status, string? Notes)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:documents:write";
}
