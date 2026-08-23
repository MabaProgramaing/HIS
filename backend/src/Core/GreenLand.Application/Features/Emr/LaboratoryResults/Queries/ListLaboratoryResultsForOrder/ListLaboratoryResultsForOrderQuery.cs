using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.LaboratoryResults.DTOs;

namespace GreenLand.Application.Features.Emr.LaboratoryResults.Queries.ListLaboratoryResultsForOrder;

public sealed record ListLaboratoryResultsForOrderQuery(Guid ClinicalOrderId)
    : IQuery<Result<IReadOnlyList<LaboratoryResultDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:lab-results:read";
}
