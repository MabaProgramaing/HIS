using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Absences.Commands.ReclassifyAbsence;

public sealed class ReclassifyAbsenceCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<ReclassifyAbsenceCommand, Result>
{
    public async Task<Result> Handle(ReclassifyAbsenceCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<AbsenceRecord>();
        var absence = await repository.GetByIdAsync(request.AbsenceRecordId, cancellationToken);

        if (absence is null)
            return Result.Failure(Error.NotFound("AbsenceRecord.NotFound", $"Absence record '{request.AbsenceRecordId}' was not found."));

        if (request.LeaveRequestId is not null && await unitOfWork.Repository<LeaveRequest>().GetByIdAsync(request.LeaveRequestId.Value, cancellationToken) is null)
            return Result.Failure(Error.NotFound("LeaveRequest.NotFound", $"Leave request '{request.LeaveRequestId}' was not found."));

        absence.Reclassify(request.AbsenceType, request.LeaveRequestId, request.Notes);

        repository.Update(absence);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
