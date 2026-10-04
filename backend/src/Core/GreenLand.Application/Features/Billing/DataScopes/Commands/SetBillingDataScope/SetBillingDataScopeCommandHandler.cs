using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.DataScopes.Commands.SetBillingDataScope;

public sealed class SetBillingDataScopeCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<SetBillingDataScopeCommand, Result>
{
    public async Task<Result> Handle(SetBillingDataScopeCommand request, CancellationToken cancellationToken)
    {
        if (!await dbContext.AppUsers.AsNoTracking().AnyAsync(u => u.Id == request.UserId, cancellationToken))
            return Result.Failure(Error.NotFound("BillingDataScope.UserNotFound", $"User '{request.UserId}' was not found."));

        if (request.BranchId is { } branchId && !await dbContext.Branches.AsNoTracking().AnyAsync(b => b.Id == branchId && b.IsActive, cancellationToken))
            return Result.Failure(Error.Validation("BillingDataScope.InvalidBranch", "The specified branch does not exist or is deactivated."));

        if (request.CompanyId is { } companyId && !await dbContext.Companies.AsNoTracking().AnyAsync(c => c.Id == companyId && c.IsActive, cancellationToken))
            return Result.Failure(Error.Validation("BillingDataScope.InvalidCompany", "The specified company does not exist or is deactivated."));

        var scope = await dbContext.BillingDataScopes.FirstOrDefaultAsync(s => s.UserId == request.UserId, cancellationToken);

        if (scope is null)
            dbContext.BillingDataScopes.Add(BillingDataScope.Create(request.UserId, request.BranchId, request.CompanyId));
        else
            scope.Set(request.BranchId, request.CompanyId);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
