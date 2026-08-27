using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.NumberingSequences.DTOs;

namespace GreenLand.Application.Features.Hr.NumberingSequences.Queries.ListNumberingSequences;

public sealed record ListNumberingSequencesQuery(
    Guid? FacilityId = null,
    bool IncludeInactive = false) : IQuery<Result<List<NumberingSequenceDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:numbering-sequences:read";
}
