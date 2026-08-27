using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.Patients.Commands.SetPatientStatus;

public sealed class MarkPatientDeceasedCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<MarkPatientDeceasedCommand, Result>
{
    public async Task<Result> Handle(MarkPatientDeceasedCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Patient>();
        var patient = await repository.GetByIdAsync(request.PatientId, cancellationToken);

        if (patient is null)
            return Result.Failure(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        try
        {
            patient.MarkDeceased(request.DeceasedAt);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Patient.AlreadyDeceased", ex.Message));
        }

        repository.Update(patient);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class SetPatientVipCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetPatientVipCommand, Result>
{
    public async Task<Result> Handle(SetPatientVipCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Patient>();
        var patient = await repository.GetByIdAsync(request.PatientId, cancellationToken);

        if (patient is null)
            return Result.Failure(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        patient.SetVip(request.IsVip);
        repository.Update(patient);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
