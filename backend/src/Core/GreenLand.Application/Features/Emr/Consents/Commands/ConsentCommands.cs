using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.Consents.Commands;

public sealed record CaptureConsentCommand(
    Guid PatientId,
    string? ConsentTypeName,
    ConsentGivenBy GivenBy,
    Guid? ConsentTypeItemId = null,
    Guid? EncounterId = null,
    string? GuardianName = null,
    int Version = 1,
    string? WitnessName = null,
    string? SignatureReference = null,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:consents:write";
}

public sealed record WithdrawConsentCommand(Guid ConsentId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:consents:write";
}
