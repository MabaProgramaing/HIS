using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Numbering.DTOs;

namespace GreenLand.Application.Features.Billing.Numbering.Queries.ListNumberingSequences;

public sealed record ListNumberingSequencesQuery : IQuery<Result<IReadOnlyList<NumberingSequenceDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:numbering-sequences:read";
}
