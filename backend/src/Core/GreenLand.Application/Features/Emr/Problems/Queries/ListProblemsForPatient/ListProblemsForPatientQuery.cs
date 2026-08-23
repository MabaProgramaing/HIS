using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Problems.DTOs;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.Problems.Queries.ListProblemsForPatient;

public sealed record ListProblemsForPatientQuery(Guid PatientId, ProblemStatus? Status, ProblemChronicity? Chronicity)
    : IQuery<Result<IReadOnlyList<ProblemDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:problems:read";
}
