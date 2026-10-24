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

        if (request.RequiredOutcomeInstruments is { Count: > 0 } instruments)
        {
            try
            {
                followUp.RequireOutcomeMeasures(instruments);
            }
            catch (ArgumentException ex)
            {
                return Result.Failure<Guid>(Error.Validation("FollowUp.UnknownInstrument", ex.Message));
            }
        }

        await unitOfWork.Repository<FollowUp>().AddAsync(followUp, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(followUp.Id);
    }
}

public sealed class LinkFollowUpAppointmentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<LinkFollowUpAppointmentCommand, Result>
{
    public async Task<Result> Handle(LinkFollowUpAppointmentCommand request, CancellationToken cancellationToken)
    {
        var followUp = await dbContext.FollowUps.FirstOrDefaultAsync(f => f.Id == request.FollowUpId, cancellationToken);

        if (followUp is null)
            return Result.Failure(FollowUpAppointments.NotFound(request.FollowUpId));

        var error = await FollowUpAppointments.LinkAsync(dbContext, followUp, request.AppointmentId, cancellationToken);
        if (error is not null)
            return Result.Failure(error);

        unitOfWork.Repository<FollowUp>().Update(followUp);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException)
        {
            return Result.Failure(FollowUpAppointments.AppointmentTaken);
        }

        return Result.Success();
    }
}

/// <summary>
/// Keeps a follow-up and the appointment booked for it in step, called from the appointment handlers in the
/// same save: an attended appointment completes its follow-up; a cancelled or missed one puts the follow-up
/// back to planned so it is booked again rather than silently lost.
/// </summary>
public static class FollowUpAppointments
{
    public static Error NotFound(Guid id) => Error.NotFound("FollowUp.NotFound", $"Follow-up '{id}' was not found.");

    public static readonly Error AppointmentTaken = Error.Conflict(
        "FollowUp.AppointmentTaken", "That appointment is already linked to another follow-up.");

    /// <summary>Links <paramref name="appointmentId"/> to the (tracked) follow-up after checking they belong together.</summary>
    public static async Task<Error?> LinkAsync(
        IApplicationDbContext dbContext, FollowUp followUp, Guid appointmentId, CancellationToken cancellationToken)
    {
        var appointment = await dbContext.Appointments.AsNoTracking()
            .Where(a => a.Id == appointmentId)
            .Select(a => new { a.PatientId, a.Status })
            .FirstOrDefaultAsync(cancellationToken);

        if (appointment is null || appointment.PatientId != followUp.PatientId)
            return Error.Validation("FollowUp.InvalidAppointment", "The appointment is not this patient's.");

        if (appointment.Status is not (AppointmentStatus.Booked or AppointmentStatus.CheckedIn))
            return Error.Validation("FollowUp.InvalidAppointment", "Only a booked or checked-in appointment can be linked.");

        if (await dbContext.FollowUps.AsNoTracking().AnyAsync(f => f.AppointmentId == appointmentId && f.Id != followUp.Id, cancellationToken))
            return AppointmentTaken;

        try
        {
            followUp.LinkAppointment(appointmentId);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Error.Conflict("FollowUp.InvalidStatus", ex.Message);
        }

        return null;
    }

    /// <summary>The patient attended: the follow-up it was booked for is done.</summary>
    public static async Task CompleteForAppointmentAsync(
        IApplicationDbContext dbContext, IUnitOfWork unitOfWork, Guid appointmentId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        foreach (var followUp in await LinkedAsync(dbContext, appointmentId, cancellationToken))
        {
            followUp.Complete(at);
            unitOfWork.Repository<FollowUp>().Update(followUp);
        }
    }

    /// <summary>The appointment was cancelled or missed: the follow-up is still owed.</summary>
    public static async Task ReleaseForAppointmentAsync(
        IApplicationDbContext dbContext, IUnitOfWork unitOfWork, Guid appointmentId, CancellationToken cancellationToken)
    {
        foreach (var followUp in await LinkedAsync(dbContext, appointmentId, cancellationToken))
        {
            followUp.ReleaseAppointment();
            unitOfWork.Repository<FollowUp>().Update(followUp);
        }
    }

    private static Task<List<FollowUp>> LinkedAsync(IApplicationDbContext dbContext, Guid appointmentId, CancellationToken cancellationToken) =>
        dbContext.FollowUps.Where(f => f.AppointmentId == appointmentId && f.Status == FollowUpStatus.Scheduled).ToListAsync(cancellationToken);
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

public sealed class SetFollowUpOutcomeMeasuresCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SetFollowUpOutcomeMeasuresCommand, Result>
{
    public async Task<Result> Handle(SetFollowUpOutcomeMeasuresCommand request, CancellationToken cancellationToken)
    {
        var followUp = await dbContext.FollowUps.FirstOrDefaultAsync(f => f.Id == request.FollowUpId, cancellationToken);
        if (followUp is null)
            return Result.Failure(Error.NotFound("FollowUp.NotFound", $"Follow-up '{request.FollowUpId}' was not found."));

        try
        {
            followUp.RequireOutcomeMeasures(request.InstrumentCodes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("FollowUp.UnknownInstrument", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("FollowUp.Closed", ex.Message));
        }

        unitOfWork.Repository<FollowUp>().Update(followUp);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
