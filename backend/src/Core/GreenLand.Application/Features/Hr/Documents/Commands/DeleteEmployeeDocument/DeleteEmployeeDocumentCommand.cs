using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Documents.Commands.DeleteEmployeeDocument;

public sealed record DeleteEmployeeDocumentCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:documents:write";
}
