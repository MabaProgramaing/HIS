using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.ExpenseClaims.Commands.AddExpenseClaimLine;

public sealed class AddExpenseClaimLineCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<AddExpenseClaimLineCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddExpenseClaimLineCommand request, CancellationToken cancellationToken)
    {
        var claimRepository = unitOfWork.Repository<ExpenseClaim>();
        var claim = await claimRepository.GetByIdAsync(request.ExpenseClaimId, cancellationToken);

        if (claim is null)
            return Result.Failure<Guid>(Error.NotFound("ExpenseClaim.NotFound", $"Expense claim '{request.ExpenseClaimId}' was not found."));

        if (claim.Status != ExpenseClaimStatus.Draft)
            return Result.Failure<Guid>(Error.Conflict("ExpenseClaim.NotDraft", "Only a draft claim's lines can be edited."));

        var line = ExpenseClaimLine.Create(request.ExpenseClaimId, request.Category, request.Amount, request.Currency, request.Description);
        await unitOfWork.Repository<ExpenseClaimLine>().AddAsync(line, cancellationToken);

        var existingTotal = await dbContext.ExpenseClaimLines.AsNoTracking()
            .Where(l => l.ExpenseClaimId == request.ExpenseClaimId)
            .SumAsync(l => (decimal?)l.Amount, cancellationToken) ?? 0m;

        claim.RecalculateTotal(existingTotal + request.Amount);
        claimRepository.Update(claim);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(line.Id);
    }
}
