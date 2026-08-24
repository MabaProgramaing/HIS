using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Absences.Commands.EscalateAbsence;

public sealed class EscalateAbsenceCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<EscalateAbsenceCommand, Result>
{
    public async Task<Result> Handle(EscalateAbsenceCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<AbsenceRecord>();
        var absence = await repository.GetByIdAsync(request.AbsenceRecordId, cancellationToken);

        if (absence is null)
            return Result.Failure(Error.NotFound("AbsenceRecord.NotFound", $"Absence record '{request.AbsenceRecordId}' was not found."));

        if (absence.IsEscalated)
            return Result.Failure(Error.Conflict("AbsenceRecord.AlreadyEscalated", "This absence has already been escalated."));

        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.EscalatedBy, cancellationToken) is null)
            return Result.Failure(Error.Validation("AbsenceRecord.InvalidEscalatedBy", "The specified escalating employee does not exist."));

        absence.Escalate(request.EscalatedBy, request.Notes, dateTimeProvider.UtcNow);

        repository.Update(absence);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
