using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Budgets.Commands.CreateBudgetVersion;

public sealed class CreateBudgetVersionCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateBudgetVersionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateBudgetVersionCommand request, CancellationToken cancellationToken)
    {
        var source = await dbContext.Budgets.AsNoTracking().Include(b => b.Lines).FirstOrDefaultAsync(b => b.Id == request.SourceBudgetId, cancellationToken);

        if (source is null)
            return Result.Failure<Guid>(Error.NotFound("Budget.NotFound", "The budget to start from was not found."));

        var code = request.Code.Trim().ToUpperInvariant();

        if (await dbContext.Budgets.AsNoTracking().AnyAsync(b => b.Code == code, cancellationToken))
            return Result.Failure<Guid>(Error.Conflict("Budget.CodeTaken", $"Budget code '{code}' is already in use."));

        if (source.Version == BudgetVersion.Forecast)
            return Result.Failure<Guid>(Error.Validation("Budget.ForecastIsNotABasis", "A forecast cannot be the basis of another budget."));

        // Only the current plan can be revised: revising something already replaced would fork the year into two live budgets.
        if (request.Version == BudgetVersion.Revised)
        {
            var replacedBy = await dbContext.Budgets.AsNoTracking()
                .Where(b => b.Version == BudgetVersion.Revised && b.SourceBudgetId == source.Id)
                .Select(b => b.Code).FirstOrDefaultAsync(cancellationToken);

            if (replacedBy is not null)
            {
                return Result.Failure<Guid>(Error.Conflict(
                    "Budget.AlreadyRevised", $"Budget '{source.Code}' has already been revised by '{replacedBy}'; revise that one instead."));
            }
        }

        Budget budget;

        try
        {
            budget = Budget.CreateVersion(request.Code, request.Name, source, request.Version);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return Result.Failure<Guid>(Error.Validation("Budget.Invalid", exception.Message));
        }

        await unitOfWork.Repository<Budget>().AddAsync(budget, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(budget.Id);
    }
}
