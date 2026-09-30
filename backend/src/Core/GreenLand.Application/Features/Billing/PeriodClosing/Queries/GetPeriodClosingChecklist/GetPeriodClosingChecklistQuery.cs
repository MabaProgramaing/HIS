using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PeriodClosing.DTOs;

namespace GreenLand.Application.Features.Billing.PeriodClosing.Queries.GetPeriodClosingChecklist;

public sealed record GetPeriodClosingChecklistQuery(Guid FiscalPeriodId) : IQuery<Result<PeriodClosingChecklistDto>>, IRequirePermission
{
    public string PermissionCode => "billing:period-closing-checklist:read";
}
