using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PolicyDocuments.Commands.UploadPolicyDocument;

public sealed record UploadPolicyDocumentCommand(
    string Title, string? Category, Stream FileContent, string FileName, string ContentType)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:policy-documents:write";
}
