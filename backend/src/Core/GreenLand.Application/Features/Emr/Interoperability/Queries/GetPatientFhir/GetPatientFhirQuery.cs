using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Interoperability.FhirR4;

namespace GreenLand.Application.Features.Emr.Interoperability.Queries.GetPatientFhir;

public sealed record GetPatientFhirQuery(Guid Id) : IQuery<Result<FhirPatient>>, IRequirePermission
{
    public string PermissionCode => "emr:patients:read";
}
