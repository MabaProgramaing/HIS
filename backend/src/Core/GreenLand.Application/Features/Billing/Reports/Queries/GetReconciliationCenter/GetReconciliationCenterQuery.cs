using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports.DTOs;

namespace GreenLand.Application.Features.Billing.Reports.Queries.GetReconciliationCenter;

/// <summary>Spec §115 Financial Reconciliation Center: one call combining the AR, AP, Tax, and Fixed
/// Asset subledger-to-GL reconciliations plus the global Bank unreconciled figure, so a controller
/// doesn't have to hit five endpoints to see the same page a single dashboard should show.</summary>
public sealed record GetReconciliationCenterQuery : IQuery<Result<ReconciliationCenterDto>>, IRequirePermission
{
    public string PermissionCode => "billing:journal-entries:read";
}
