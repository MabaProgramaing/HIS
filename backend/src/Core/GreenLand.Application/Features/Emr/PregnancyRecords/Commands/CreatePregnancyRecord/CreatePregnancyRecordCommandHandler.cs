using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.PregnancyRecords.Commands.CreatePregnancyRecord;

public sealed class CreatePregnancyRecordCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreatePregnancyRecordCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreatePregnancyRecordCommand request, CancellationToken cancellationToken)
    {
        var patientExists = await dbContext.Patients.AsNoTracking().AnyAsync(p => p.Id == request.PatientId, cancellationToken);

        if (!patientExists)
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        PregnancyRecord record;

        try
        {
            record = PregnancyRecord.Create(
                request.PatientId, request.EstimatedDueDate, request.Gravidity, request.Parity, request.LastMenstrualPeriodDate, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PregnancyRecord.InvalidRequest", ex.Message));
        }

        var repository = unitOfWork.Repository<PregnancyRecord>();
        await repository.AddAsync(record, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(record.Id);
    }
}
