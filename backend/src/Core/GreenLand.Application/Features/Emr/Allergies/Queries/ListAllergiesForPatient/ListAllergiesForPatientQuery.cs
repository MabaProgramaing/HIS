using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Allergies.DTOs;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.Allergies.Queries.ListAllergiesForPatient;

public sealed record ListAllergiesForPatientQuery(Guid PatientId, AllergyStatus? Status)
    : IQuery<Result<IReadOnlyList<AllergyDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:allergies:read";
}
