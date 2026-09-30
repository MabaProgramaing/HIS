using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Budgets.Commands.SetBudgetLineAmount;

public sealed class SetBudgetLineAmountCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<SetBudgetLineAmountCommand, Result>
{
    public async Task<Result> Handle(SetBudgetLineAmountCommand request, CancellationToken cancellationToken)
    {
        var budget = await dbContext.Budgets.Include(b => b.Lines).FirstOrDefaultAsync(b => b.Id == request.BudgetId, cancellationToken);

        if (budget is null || budget.Lines.All(l => l.Id != request.LineId))
            return Result.Failure(Error.NotFound("BudgetLine.NotFound", "The budget line was not found."));

        if (await BudgetEditRules.IsSupersededAsync(dbContext, budget, cancellationToken))
            return Result.Failure(BudgetEditRules.SupersededError(budget));

        try
        {
            budget.SetLineAmount(request.LineId, request.BudgetedAmount);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return Result.Failure(Error.Conflict("Budget.LinesFixed", exception.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
