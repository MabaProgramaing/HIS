using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.ExpenseClaims.Commands.CreateExpenseClaim;

public sealed class CreateExpenseClaimCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateExpenseClaimCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateExpenseClaimCommand request, CancellationToken cancellationToken)
    {
        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        if (request.CostCenterId is not null && await unitOfWork.Repository<CostCenter>().GetByIdAsync(request.CostCenterId.Value, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("CostCenter.NotFound", $"Cost center '{request.CostCenterId}' was not found."));

        var numberTaken = await dbContext.ExpenseClaims.AsNoTracking()
            .AnyAsync(c => c.ClaimNumber == request.ClaimNumber.Trim().ToUpper(), cancellationToken);

        if (numberTaken)
            return Result.Failure<Guid>(Error.Conflict("ExpenseClaim.NumberTaken", $"Claim number '{request.ClaimNumber}' is already in use."));

        var claim = ExpenseClaim.Create(request.EmployeeId, request.ClaimNumber, request.Currency, request.CostCenterId);

        await unitOfWork.Repository<ExpenseClaim>().AddAsync(claim, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(claim.Id);
    }
}
