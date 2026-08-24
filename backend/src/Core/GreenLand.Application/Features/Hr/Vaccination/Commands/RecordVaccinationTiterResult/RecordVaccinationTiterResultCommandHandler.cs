using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Vaccination.Commands.RecordVaccinationTiterResult;

public sealed class RecordVaccinationTiterResultCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<RecordVaccinationTiterResultCommand, Result>
{
    public async Task<Result> Handle(RecordVaccinationTiterResultCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<VaccinationRecord>();

        var record = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (record is null)
            return Result.Failure(Error.NotFound("VaccinationRecord.NotFound", $"Vaccination record '{request.Id}' was not found."));

        if (record.TiterResult is not null)
            return Result.Failure(Error.Conflict("VaccinationRecord.TiterAlreadyRecorded", "A titer result has already been recorded for this dose."));

        record.RecordTiterResult(request.TiterResult, request.ImmunityStatus);

        repository.Update(record);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
