using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Fppe.Commands.CreateFppeEvaluation;

public sealed class CreateFppeEvaluationCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateFppeEvaluationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateFppeEvaluationCommand request, CancellationToken cancellationToken)
    {
        var employeeExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.EmployeeId, cancellationToken);

        if (!employeeExists)
            return Result.Failure<Guid>(Error.Validation("FppeEvaluation.InvalidEmployee", "The specified employee does not exist."));

        var reviewerExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.ReviewerId, cancellationToken);

        if (!reviewerExists)
            return Result.Failure<Guid>(Error.Validation("FppeEvaluation.InvalidReviewer", "The specified reviewer does not exist."));

        if (request.RelatedPrivilegeRequestId is not null)
        {
            var privilegeRequestExists = await dbContext.PrivilegeRequests.AsNoTracking().AnyAsync(r => r.Id == request.RelatedPrivilegeRequestId, cancellationToken);

            if (!privilegeRequestExists)
                return Result.Failure<Guid>(Error.Validation("FppeEvaluation.InvalidPrivilegeRequest", "The specified privilege request does not exist."));
        }

        var evaluation = FppeEvaluation.Create(
            request.EmployeeId, request.Reason, request.RelatedPrivilegeRequestId, request.PeriodStart, request.PeriodEnd, request.ReviewerId, request.RequiredCases);

        await unitOfWork.Repository<FppeEvaluation>().AddAsync(evaluation, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(evaluation.Id);
    }
}
