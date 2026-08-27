using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ExpenseClaims.Commands.AddExpenseClaimLine;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Expenses;

public sealed record EssAddMyExpenseClaimLineCommand(Guid ExpenseClaimId, ExpenseCategory Category, decimal Amount, string Currency, string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssAddMyExpenseClaimLineCommandValidator : AbstractValidator<EssAddMyExpenseClaimLineCommand>
{
    public EssAddMyExpenseClaimLineCommandValidator()
    {
        RuleFor(x => x.ExpenseClaimId).NotEmpty();
        RuleFor(x => x.Category).IsInEnum();
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.Description).MaximumLength(1000);
    }
}

public sealed class EssAddMyExpenseClaimLineCommandHandler(ICurrentEmployeeResolver employeeResolver, IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<EssAddMyExpenseClaimLineCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(EssAddMyExpenseClaimLineCommand request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<Guid>(employeeResult.FirstError);

        var claim = await unitOfWork.Repository<ExpenseClaim>().GetByIdAsync(request.ExpenseClaimId, cancellationToken);

        if (claim is null)
            return Result.Failure<Guid>(Error.NotFound("ExpenseClaim.NotFound", $"Expense claim '{request.ExpenseClaimId}' was not found."));

        if (claim.EmployeeId != employeeResult.Value.Id)
            return Result.Failure<Guid>(Error.Forbidden("Ess.NotYourClaim", "You can only add lines to your own expense claims."));

        var command = new AddExpenseClaimLineCommand(request.ExpenseClaimId, request.Category, request.Amount, request.Currency, request.Description);

        return await new AddExpenseClaimLineCommandHandler(unitOfWork, dbContext).Handle(command, cancellationToken);
    }
}
