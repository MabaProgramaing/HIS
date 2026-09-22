using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Budgets.Commands.AddBudgetLine;

public sealed class AddBudgetLineCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<AddBudgetLineCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddBudgetLineCommand request, CancellationToken cancellationToken)
    {
        var budget = await dbContext.Budgets.Include(b => b.Lines).FirstOrDefaultAsync(b => b.Id == request.BudgetId, cancellationToken);

        if (budget is null)
            return Result.Failure<Guid>(Error.NotFound("BudgetLine.NotFound", $"Budget '{request.BudgetId}' was not found."));

        if (await BudgetEditRules.IsSupersededAsync(dbContext, budget, cancellationToken))
            return Result.Failure<Guid>(BudgetEditRules.SupersededError(budget));

        var account = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.AccountId, cancellationToken);

        if (account is null || !account.IsPostingAccount || !account.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "BudgetLine.InvalidAccount", $"Account must be an active posting account (was {(account is null ? "not found" : account.Code)})."));

        if (request.CostCenterId is { } costCenterId)
        {
            var costCenter = await dbContext.BillingCostCenters.AsNoTracking().FirstOrDefaultAsync(c => c.Id == costCenterId, cancellationToken);

            if (costCenter is null || !costCenter.IsActive)
                return Result.Failure<Guid>(Error.Validation(
                    "BudgetLine.InvalidCostCenter", $"Cost center must be active (was {(costCenter is null ? "not found" : costCenter.Code)})."));
        }

        if (request.DepartmentId is { } departmentId)
        {
            var department = await dbContext.Departments.AsNoTracking().FirstOrDefaultAsync(d => d.Id == departmentId, cancellationToken);

            if (department is null || !department.IsActive)
                return Result.Failure<Guid>(Error.Validation(
                    "BudgetLine.InvalidDepartment", $"Department must be active (was {(department is null ? "not found" : department.Code)})."));
        }

        if (request.BranchId is { } branchId)
        {
            var branch = await dbContext.Branches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == branchId, cancellationToken);

            if (branch is null || !branch.IsActive)
                return Result.Failure<Guid>(Error.Validation(
                    "BudgetLine.InvalidBranch", $"Branch must be active (was {(branch is null ? "not found" : branch.Code)})."));
        }

        if (request.ProjectId is { } projectId)
        {
            var project = await dbContext.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == projectId, cancellationToken);

            if (project is null || !project.IsActive)
                return Result.Failure<Guid>(Error.Validation(
                    "BudgetLine.InvalidProject", $"Project must be active (was {(project is null ? "not found" : project.Code)})."));
        }

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || fiscalPeriod.FiscalYearId != budget.FiscalYearId)
            return Result.Failure<Guid>(Error.Validation(
                "BudgetLine.InvalidFiscalPeriod", "Fiscal period must exist and belong to this budget's own fiscal year."));

        var duplicate = budget.Lines.Any(l =>
            l.AccountId == request.AccountId && l.CostCenterId == request.CostCenterId && l.FiscalPeriodId == request.FiscalPeriodId &&
            l.DepartmentId == request.DepartmentId && l.BranchId == request.BranchId && l.ProjectId == request.ProjectId);

        if (duplicate)
            return Result.Failure<Guid>(Error.Conflict(
                "BudgetLine.AlreadyExists", "This budget already has a line for that exact account, dimension scope, and fiscal period."));

        BudgetLine line;

        try
        {
            line = budget.AddLine(
                request.AccountId, request.CostCenterId, request.FiscalPeriodId, request.BudgetedAmount,
                request.DepartmentId, request.BranchId, request.ProjectId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("BudgetLine.Invalid", ex.Message));
        }

        unitOfWork.Repository<Budget>().Update(budget);

        // EF infers a newly-added child of an already-tracked, pre-existing parent as Modified
        // rather than Added -- see AddPriceListLineCommandHandler's identical line.
        dbContext.BudgetLines.Add(line);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(line.Id);
    }
}
