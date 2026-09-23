using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.NumberingSequences.DTOs;

namespace GreenLand.Application.Features.Hr.NumberingSequences.Queries.ListNumberingSequences;
[CrossFacilityByDesign(
    "Admin-managed master data keyed by facility. An HR administrator configuring the estate needs to see every site's, and FacilityId is the selector for which site is being configured rather than a filter concealing the others.")]

public sealed record ListNumberingSequencesQuery(
    Guid? FacilityId = null,
    bool IncludeInactive = false) : IQuery<Result<List<NumberingSequenceDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:numbering-sequences:read";
}
