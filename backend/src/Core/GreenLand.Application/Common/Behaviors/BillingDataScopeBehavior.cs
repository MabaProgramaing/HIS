using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using MediatR;

namespace GreenLand.Application.Common.Behaviors;

/// <summary>
/// Spec §60 Data Scope Permissions: for any request implementing <see cref="IBranchScopedQuery"/> and/or
/// <see cref="ICompanyScopedQuery"/>, overrides its BranchId/CompanyId to the caller's own assigned value
/// whenever a restriction applies -- a user with a <c>BillingDataScope</c> assignment sees only that branch's
/// and/or company's documents regardless of what they pass, while a caller holding the matching cross-branch
/// or cross-company permission (or with no assignment at all) is left untouched. Mirrors
/// <c>FacilityScopeBehavior</c>'s shape exactly.
/// </summary>
public sealed class BillingDataScopeBehavior<TRequest, TResponse>(IBillingDataScopeResolver dataScopeResolver)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (request is IBranchScopedQuery branchScoped)
        {
            var restrictedBranchId = await dataScopeResolver.ResolveRestrictedBranchIdAsync(cancellationToken);

            if (restrictedBranchId is not null)
                branchScoped.BranchId = restrictedBranchId;
        }

        if (request is ICompanyScopedQuery companyScoped)
        {
            var restrictedCompanyId = await dataScopeResolver.ResolveRestrictedCompanyIdAsync(cancellationToken);

            if (restrictedCompanyId is not null)
                companyScoped.CompanyId = restrictedCompanyId;
        }

        return await next(cancellationToken);
    }
}
