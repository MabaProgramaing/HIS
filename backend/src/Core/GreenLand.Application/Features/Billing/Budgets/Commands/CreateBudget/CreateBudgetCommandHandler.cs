using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Budgets.Commands.CreateBudget;

public sealed class CreateBudgetCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateBudgetCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateBudgetCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var codeTaken = await dbContext.Budgets.AsNoTracking().AnyAsync(b => b.Code == code, cancellationToken);

        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict("Budget.CodeTaken", $"Budget code '{code}' is already in use."));

        var fiscalYear = await dbContext.FiscalYears.AsNoTracking().FirstOrDefaultAsync(y => y.Id == request.FiscalYearId, cancellationToken);

        if (fiscalYear is null)
            return Result.Failure<Guid>(Error.Validation("Budget.InvalidFiscalYear", "The specified fiscal year does not exist."));

        Budget budget;

        try
        {
            budget = Budget.Create(request.Code, request.Name, request.FiscalYearId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Budget.Invalid", ex.Message));
        }

        await unitOfWork.Repository<Budget>().AddAsync(budget, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(budget.Id);
    }
}
