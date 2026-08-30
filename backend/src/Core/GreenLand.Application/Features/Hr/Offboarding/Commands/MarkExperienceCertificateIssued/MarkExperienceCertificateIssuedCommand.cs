using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.MarkExperienceCertificateIssued;

/// <summary>
/// Records that the Experience Certificate (spec §98's last-but-one step) was issued. Actually generating
/// the document reuses the existing HR Letter Generation engine (spec §94, Phase 2, <c>Features/Hr/Letters</c>)
/// -- HR renders a certificate-type <c>LetterTemplate</c> for the employee there; this command only flips
/// the recorded flag on the case once that's done, rather than this phase building a second document engine.
/// </summary>
public sealed record MarkExperienceCertificateIssuedCommand(Guid CaseId) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:offboarding:write";

    public string EntityName => "OffboardingCase";

    public string? EntityId => CaseId.ToString();
}
