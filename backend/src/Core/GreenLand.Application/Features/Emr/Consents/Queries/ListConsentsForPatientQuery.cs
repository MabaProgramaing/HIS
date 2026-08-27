using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Consents.DTOs;

namespace GreenLand.Application.Features.Emr.Consents.Queries;

public sealed record ListConsentsForPatientQuery(Guid PatientId)
    : IQuery<Result<IReadOnlyList<PatientConsentDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:consents:read";
}
