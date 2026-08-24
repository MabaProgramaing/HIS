using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Candidates.Commands.UploadCandidateDocument;

public sealed record UploadCandidateDocumentCommand(
    Guid CandidateId, CandidateDocumentType DocumentType, Stream FileContent, string FileName, string ContentType)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:candidates:write";
}
