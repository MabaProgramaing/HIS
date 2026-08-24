using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.ExpenseClaims.Commands.UpdateExpenseClaimLine;

public sealed class UpdateExpenseClaimLineCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<UpdateExpenseClaimLineCommand, Result>
{
    public async Task<Result> Handle(UpdateExpenseClaimLineCommand request, CancellationToken cancellationToken)
    {
        var lineRepository = unitOfWork.Repository<ExpenseClaimLine>();
        var line = await lineRepository.GetByIdAsync(request.Id, cancellationToken);

        if (line is null)
            return Result.Failure(Error.NotFound("ExpenseClaimLine.NotFound", $"Expense claim line '{request.Id}' was not found."));

        var claimRepository = unitOfWork.Repository<ExpenseClaim>();
        var claim = await claimRepository.GetByIdAsync(line.ExpenseClaimId, cancellationToken);

        if (claim is null || claim.Status != ExpenseClaimStatus.Draft)
            return Result.Failure(Error.Conflict("ExpenseClaim.NotDraft", "Only a draft claim's lines can be edited."));

        line.Update(request.Category, request.Amount, request.Currency, request.Description);
        lineRepository.Update(line);

        var otherLinesTotal = await dbContext.ExpenseClaimLines.AsNoTracking()
            .Where(l => l.ExpenseClaimId == claim.Id && l.Id != request.Id)
            .SumAsync(l => (decimal?)l.Amount, cancellationToken) ?? 0m;

        claim.RecalculateTotal(otherLinesTotal + request.Amount);
        claimRepository.Update(claim);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
