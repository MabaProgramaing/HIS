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

public sealed class EssCreateMyExpenseClaimCommandHandler(
    ICurrentEmployeeResolver employeeResolver,
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDocumentNumberGenerator documentNumbers)
    : IRequestHandler<EssCreateMyExpenseClaimCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(EssCreateMyExpenseClaimCommand request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<Guid>(employeeResult.FirstError);

        // Was: ExpenseClaims.IgnoreQueryFilters().CountAsync() + 1, formatted "EXP-{n:D6}" (HIS-224).
        // Counting rows is worse than the read-then-write IDocumentNumberGenerator was built to replace: two
        // concurrent claims both count N and both compute N+1, and a soft-deleted row changes the count
        // without changing the last number issued -- which is why IgnoreQueryFilters was there, and why it
        // still did not make the number right. The generator increments atomically in one
        // UPDATE ... RETURNING, and 52 other call sites already use it.
        var claimNumber = await documentNumbers.GenerateAsync("EXP", cancellationToken);

        var command = new CreateExpenseClaimCommand(employeeResult.Value.Id, claimNumber, request.Currency, request.CostCenterId);

        return await new CreateExpenseClaimCommandHandler(unitOfWork, dbContext).Handle(command, cancellationToken);
    }
}
