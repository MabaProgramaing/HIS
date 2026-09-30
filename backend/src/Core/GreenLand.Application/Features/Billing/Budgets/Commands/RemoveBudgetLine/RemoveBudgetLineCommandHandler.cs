using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Budgets.Commands.RemoveBudgetLine;

public sealed class RemoveBudgetLineCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<RemoveBudgetLineCommand, Result>
{
    public async Task<Result> Handle(RemoveBudgetLineCommand request, CancellationToken cancellationToken)
    {
        var budget = await dbContext.Budgets.AsNoTracking().FirstOrDefaultAsync(b => b.Id == request.BudgetId, cancellationToken);
        var line = await dbContext.BudgetLines.FirstOrDefaultAsync(l => l.Id == request.LineId && l.BudgetId == request.BudgetId, cancellationToken);

        if (budget is null || line is null)
            return Result.Failure(Error.NotFound("BudgetLine.NotFound", "The budget line was not found."));

        if (!budget.LinesAreEditable)
            return Result.Failure(Error.Conflict("Budget.LinesFixed", "An original budget is fixed once approved; make a revision to change it."));

        if (await BudgetEditRules.IsSupersededAsync(dbContext, budget, cancellationToken))
            return Result.Failure(BudgetEditRules.SupersededError(budget));

        dbContext.BudgetLines.Remove(line);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
