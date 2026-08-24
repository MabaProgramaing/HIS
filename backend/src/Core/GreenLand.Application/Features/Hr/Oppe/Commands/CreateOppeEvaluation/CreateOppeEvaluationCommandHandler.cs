using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Oppe.Commands.CreateOppeEvaluation;

public sealed class CreateOppeEvaluationCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateOppeEvaluationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateOppeEvaluationCommand request, CancellationToken cancellationToken)
    {
        var employeeExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.EmployeeId, cancellationToken);

        if (!employeeExists)
            return Result.Failure<Guid>(Error.Validation("OppeEvaluation.InvalidEmployee", "The specified employee does not exist."));

        var evaluation = OppeEvaluation.Create(request.EmployeeId, request.PeriodStart, request.PeriodEnd, request.MetricsSummary, request.Notes);

        await unitOfWork.Repository<OppeEvaluation>().AddAsync(evaluation, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(evaluation.Id);
    }
}
