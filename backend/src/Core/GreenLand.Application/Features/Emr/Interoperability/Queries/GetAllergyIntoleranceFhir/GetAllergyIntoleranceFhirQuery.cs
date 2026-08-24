using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Interoperability.FhirR4;

namespace GreenLand.Application.Features.Emr.Interoperability.Queries.GetAllergyIntoleranceFhir;

public sealed record GetAllergyIntoleranceFhirQuery(Guid Id) : IQuery<Result<FhirAllergyIntolerance>>, IRequirePermission
{
    public string PermissionCode => "emr:allergies:read";
}
