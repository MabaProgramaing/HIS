using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.ClinicalDocuments.Commands.VerifyDocument;

public sealed record VerifyDocumentCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:documents:write";
}
