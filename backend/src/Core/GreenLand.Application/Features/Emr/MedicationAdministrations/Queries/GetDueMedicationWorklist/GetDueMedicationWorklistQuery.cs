using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.MedicationAdministrations.DTOs;

namespace GreenLand.Application.Features.Emr.MedicationAdministrations.Queries.GetDueMedicationWorklist;

/// <param name="LookaheadMinutes">How far ahead of now a dose counts as "due"; defaults to one hour.</param>
public sealed record GetDueMedicationWorklistQuery(int LookaheadMinutes = 60)
    : IQuery<Result<IReadOnlyList<DueMedicationWorklistItemDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:mar:read";
}
