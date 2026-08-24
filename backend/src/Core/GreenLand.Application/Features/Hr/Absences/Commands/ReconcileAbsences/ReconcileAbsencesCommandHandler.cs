using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Absences.Commands.ReconcileAbsences;

public sealed class ReconcileAbsencesCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<ReconcileAbsencesCommand, Result<int>>
{
    public async Task<Result<int>> Handle(ReconcileAbsencesCommand request, CancellationToken cancellationToken)
    {
        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken) is null)
            return Result.Failure<int>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        if (request.DateTo < request.DateFrom)
            return Result.Failure<int>(Error.Validation("Absences.InvalidRange", "Date to cannot be before date from."));

        var createdCount = await AbsenceReconciliationRunner.ReconcileAsync(
            unitOfWork, dbContext, request.EmployeeId, request.DateFrom, request.DateTo, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(createdCount);
    }
}
