using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Interoperability.FhirR4;

namespace GreenLand.Application.Features.Emr.Interoperability.Queries.GetEncounterFhir;

public sealed record GetEncounterFhirQuery(Guid Id) : IQuery<Result<FhirEncounter>>, IRequirePermission
{
    public string PermissionCode => "emr:encounters:read";
}
