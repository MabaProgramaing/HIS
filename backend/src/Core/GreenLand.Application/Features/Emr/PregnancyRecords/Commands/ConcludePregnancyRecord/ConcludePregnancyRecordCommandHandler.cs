using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.PregnancyRecords.Commands.ConcludePregnancyRecord;

public sealed class ConcludePregnancyRecordCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<ConcludePregnancyRecordCommand, Result>
{
    public async Task<Result> Handle(ConcludePregnancyRecordCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PregnancyRecord>();
        var record = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (record is null)
            return Result.Failure(Error.NotFound("PregnancyRecord.NotFound", $"Pregnancy record '{request.Id}' was not found."));

        try
        {
            record.Conclude(request.Status, request.ConcludedDate, request.Outcome);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Result.Failure(Error.Conflict("PregnancyRecord.InvalidStatus", ex.Message));
        }

        repository.Update(record);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
