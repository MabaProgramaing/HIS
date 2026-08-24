using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Interoperability.FhirR4;

namespace GreenLand.Application.Features.Emr.Interoperability.Queries.GetMedicationRequestFhir;

public sealed record GetMedicationRequestFhirQuery(Guid Id) : IQuery<Result<FhirMedicationRequest>>, IRequirePermission
{
    public string PermissionCode => "emr:medications:read";
}
