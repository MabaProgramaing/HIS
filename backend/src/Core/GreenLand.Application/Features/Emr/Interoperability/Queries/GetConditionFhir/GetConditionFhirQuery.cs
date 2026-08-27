using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Interoperability.FhirR4;

namespace GreenLand.Application.Features.Emr.Interoperability.Queries.GetConditionFhir;

public sealed record GetConditionFhirQuery(Guid Id) : IQuery<Result<FhirCondition>>, IRequirePermission
{
    public string PermissionCode => "emr:diagnoses:read";
}
