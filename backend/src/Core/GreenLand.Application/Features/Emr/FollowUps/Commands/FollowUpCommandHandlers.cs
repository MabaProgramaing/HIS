using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.FollowUps.Commands;

public sealed class CreateFollowUpCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateFollowUpCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateFollowUpCommand request, CancellationToken cancellationToken)
    {
        var patientExists = await dbContext.Patients.AsNoTracking().AnyAsync(p => p.Id == request.PatientId, cancellationToken);

        if (!patientExists)
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        // Structured specialty (policy §16).
        var specialty = request.Specialty;
        if (request.SpecialtyItemId is { } specialtyItemId)
        {
            var resolved = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, specialtyItemId, "specialty", cancellationToken);
            if (resolved.IsFailure)
                return Result.Failure<Guid>(resolved.FirstError);
            specialty = resolved.Value;
        }

        if (string.IsNullOrWhiteSpace(specialty))
            return Result.Failure<Guid>(Error.Validation("FollowUp.SpecialtyRequired", "Either a specialty reference or a specialty is required."));

        var followUp = FollowUp.Create(
            request.PatientId,
            specialty,
            request.RecommendedDate,
            request.SpecialtyItemId,
            request.EncounterId,
            request.ResponsibleProviderId,
            request.Reason,
            request.Instructions);

        await unitOfWork.Repository<FollowUp>().AddAsync(followUp, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(followUp.Id);
    }
}

public sealed class ScheduleFollowUpCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<ScheduleFollowUpCommand, Result>
{
    public async Task<Result> Handle(ScheduleFollowUpCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<FollowUp>();
        var followUp = await repository.GetByIdAsync(request.FollowUpId, cancellationToken);

        if (followUp is null)
            return Result.Failure(Error.NotFound("FollowUp.NotFound", $"Follow-up '{request.FollowUpId}' was not found."));

        try
        {
            followUp.Schedule(request.AppointmentReference);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Result.Failure(Error.Conflict("FollowUp.InvalidStatus", ex.Message));
        }

        repository.Update(followUp);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class CompleteFollowUpCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CompleteFollowUpCommand, Result>
{
    public async Task<Result> Handle(CompleteFollowUpCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<FollowUp>();
        var followUp = await repository.GetByIdAsync(request.FollowUpId, cancellationToken);

        if (followUp is null)
            return Result.Failure(Error.NotFound("FollowUp.NotFound", $"Follow-up '{request.FollowUpId}' was not found."));

        try
        {
            followUp.Complete(dateTimeProvider.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("FollowUp.InvalidStatus", ex.Message));
        }

        repository.Update(followUp);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class CancelFollowUpCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CancelFollowUpCommand, Result>
{
    public async Task<Result> Handle(CancelFollowUpCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<FollowUp>();
        var followUp = await repository.GetByIdAsync(request.FollowUpId, cancellationToken);

        if (followUp is null)
            return Result.Failure(Error.NotFound("FollowUp.NotFound", $"Follow-up '{request.FollowUpId}' was not found."));

        try
        {
            followUp.Cancel();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("FollowUp.InvalidStatus", ex.Message));
        }

        repository.Update(followUp);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
