using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.BankReconciliations.Queries.GetBankUnreconciledSummary;
using GreenLand.Application.Features.Billing.Reports.DTOs;
using GreenLand.Application.Features.Billing.Reports.Queries.GetApReconciliation;
using GreenLand.Application.Features.Billing.Reports.Queries.GetArReconciliation;
using GreenLand.Application.Features.Billing.Reports.Queries.GetFixedAssetReconciliation;
using GreenLand.Application.Features.Billing.Tax.Queries.GetTaxReconciliation;
using MediatR;

namespace GreenLand.Application.Features.Billing.Reports.Queries.GetReconciliationCenter;

public sealed class GetReconciliationCenterQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<GetReconciliationCenterQuery, Result<ReconciliationCenterDto>>
{
    public async Task<Result<ReconciliationCenterDto>> Handle(GetReconciliationCenterQuery request, CancellationToken cancellationToken)
    {
        // Composes the individual reconciliation handlers directly rather than duplicating each
        // one's own aggregation logic here -- every one of them is a pure, stateless read (just
        // dbContext in, a DTO out), so calling Handle() straight through skips only the outer
        // pipeline's own permission check, which this query's own IRequirePermission already covers
        // for the four that share its exact permission code.
        var ar = (await new GetArReconciliationQueryHandler(dbContext).Handle(new GetArReconciliationQuery(), cancellationToken)).Value;
        var ap = (await new GetApReconciliationQueryHandler(dbContext).Handle(new GetApReconciliationQuery(), cancellationToken)).Value;
        var tax = (await new GetTaxReconciliationQueryHandler(dbContext).Handle(new GetTaxReconciliationQuery(), cancellationToken)).Value;
        var fixedAsset = (await new GetFixedAssetReconciliationQueryHandler(dbContext).Handle(new GetFixedAssetReconciliationQuery(), cancellationToken)).Value;

        // Bank has its own, different permission (spec §115's own dashboard is read across several
        // subledgers a caller doesn't necessarily all have access to) -- omitted rather than failing
        // the whole call, the same "each section only shown to someone who could open the records
        // behind it" rule the Alerts dashboard already follows.
        var bank = currentUser.HasPermission("billing:bank-reconciliations:read")
            ? (await new GetBankUnreconciledSummaryQueryHandler(dbContext, currentUser).Handle(new GetBankUnreconciledSummaryQuery(), cancellationToken)).Value
            : null;

        return Result.Success(new ReconciliationCenterDto(ar, ap, tax, fixedAsset, bank));
    }
}
