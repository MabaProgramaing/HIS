using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.Adt.Commands.DischargeAdmission;

public sealed class DischargeAdmissionCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<DischargeAdmissionCommand, Result>
{
    public async Task<Result> Handle(DischargeAdmissionCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Admission>();
        var admission = await repository.GetByIdAsync(request.AdmissionId, cancellationToken);

        if (admission is null)
            return Result.Failure(Error.NotFound("Admission.NotFound", $"Admission '{request.AdmissionId}' was not found."));

        try
        {
            admission.Discharge(dateTimeProvider.UtcNow, request.Disposition);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Admission.InvalidStatus", ex.Message));
        }

        var bedRepository = unitOfWork.Repository<Bed>();
        var bed = await bedRepository.GetByIdAsync(admission.BedId, cancellationToken);

        if (bed is not null)
        {
            bed.Release();
            bedRepository.Update(bed);
        }

        repository.Update(admission);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class PlanAdmissionDischargeCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<PlanAdmissionDischargeCommand, Result>
{
    public async Task<Result> Handle(PlanAdmissionDischargeCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Admission>();
        var admission = await repository.GetByIdAsync(request.AdmissionId, cancellationToken);

        if (admission is null)
            return Result.Failure(Error.NotFound("Admission.NotFound", $"Admission '{request.AdmissionId}' was not found."));

        try
        {
            admission.PlanDischarge(request.PlannedDischargeAt);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Admission.InvalidStatus", ex.Message));
        }

        repository.Update(admission);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class CancelAdmissionCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CancelAdmissionCommand, Result>
{
    public async Task<Result> Handle(CancelAdmissionCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Admission>();
        var admission = await repository.GetByIdAsync(request.AdmissionId, cancellationToken);

        if (admission is null)
            return Result.Failure(Error.NotFound("Admission.NotFound", $"Admission '{request.AdmissionId}' was not found."));

        try
        {
            admission.Cancel(request.Reason);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Result.Failure(Error.Conflict("Admission.InvalidStatus", ex.Message));
        }

        var bedRepository = unitOfWork.Repository<Bed>();
        var bed = await bedRepository.GetByIdAsync(admission.BedId, cancellationToken);

        if (bed is not null)
        {
            bed.Release();
            bedRepository.Update(bed);
        }

        repository.Update(admission);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
