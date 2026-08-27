using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ExpenseClaims.Commands.CreateExpenseClaim;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Ess.Expenses;

/// <summary>Claim number is auto-assigned (like <c>HrTicket.TicketNumber</c>) since an employee submitting through ESS has no reason to supply one themselves -- the HR-facing ExpenseClaimsController still lets HR supply one explicitly for claims they enter on an employee's behalf.</summary>
public sealed record EssCreateMyExpenseClaimCommand(string Currency, Guid? CostCenterId) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssCreateMyExpenseClaimCommandValidator : AbstractValidator<EssCreateMyExpenseClaimCommand>
{
    public EssCreateMyExpenseClaimCommandValidator()
    {
        RuleFor(x => x.Currency).NotEmpty().Length(3);
    }
}

public sealed class EssCreateMyExpenseClaimCommandHandler(ICurrentEmployeeResolver employeeResolver, IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<EssCreateMyExpenseClaimCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(EssCreateMyExpenseClaimCommand request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<Guid>(employeeResult.FirstError);

        var sequence = await dbContext.ExpenseClaims.IgnoreQueryFilters().CountAsync(cancellationToken) + 1;
        var claimNumber = $"EXP-{sequence:D6}";

        var command = new CreateExpenseClaimCommand(employeeResult.Value.Id, claimNumber, request.Currency, request.CostCenterId);

        return await new CreateExpenseClaimCommandHandler(unitOfWork, dbContext).Handle(command, cancellationToken);
    }
}
