using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Application.Features.Emr.NursingTasks;
using MediatR;

namespace GreenLand.Application.Features.Emr.Adt.Commands.DischargeAdmission;

public sealed class DischargeAdmissionCommandHandler(
    IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider, IApplicationDbContext dbContext, ICurrentUserService currentUser)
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

        // The patient left the ward: their open nursing work closes with them.
        await NursingTaskQueue.CloseForDischargeAsync(
            dbContext, unitOfWork, admission.PatientId, currentUser.UserId, dateTimeProvider.UtcNow, cancellationToken);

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

public sealed class CancelAdmissionCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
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

        await NursingTaskQueue.CloseForDischargeAsync(
            dbContext, unitOfWork, admission.PatientId, currentUser.UserId, dateTimeProvider.UtcNow, cancellationToken);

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
