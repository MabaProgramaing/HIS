using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Credentials.Commands.CompleteCredentialVerification;

public sealed record CompleteCredentialVerificationCommand(
    Guid CredentialVerificationId, PsvStatus VerificationResult, string? EvidenceNotes, bool IsPrimarySourceVerified) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:credentials:write";
}
