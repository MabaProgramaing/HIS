using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Probation.Commands.StartProbation;

public sealed class StartProbationCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<StartProbationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(StartProbationCommand request, CancellationToken cancellationToken)
    {
        var employeeExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.EmployeeId, cancellationToken);

        if (!employeeExists)
            return Result.Failure<Guid>(Error.Validation("Probation.InvalidEmployee", "The specified employee does not exist."));

        if (request.ContractId is not null)
        {
            var contractExists = await dbContext.EmploymentContracts.AsNoTracking()
                .AnyAsync(c => c.Id == request.ContractId && c.EmployeeId == request.EmployeeId, cancellationToken);

            if (!contractExists)
                return Result.Failure<Guid>(Error.Validation("Probation.InvalidContract", "The specified contract does not exist for this employee."));
        }

        var hasOpenRecord = await dbContext.ProbationRecords.AsNoTracking()
            .AnyAsync(r => r.EmployeeId == request.EmployeeId
                && (r.Status == ProbationStatus.InProgress || r.Status == ProbationStatus.Extended || r.Status == ProbationStatus.ImprovementPlan),
                cancellationToken);

        if (hasOpenRecord)
            return Result.Failure<Guid>(Error.Conflict("Probation.AlreadyOpen", "This employee already has an open probation record."));

        var record = ProbationRecord.Create(request.EmployeeId, request.ContractId, request.StartDate, request.PeriodMonths);

        var repository = unitOfWork.Repository<ProbationRecord>();
        await repository.AddAsync(record, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(record.Id);
    }
}
