using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.MedicationAdministrations.Commands;

public sealed class ScheduleMedicationAdministrationCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<ScheduleMedicationAdministrationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ScheduleMedicationAdministrationCommand request, CancellationToken cancellationToken)
    {
        var order = await dbContext.MedicationOrders.AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == request.MedicationOrderId, cancellationToken);

        if (order is null)
            return Result.Failure<Guid>(Error.NotFound("MedicationOrder.NotFound", $"Medication order '{request.MedicationOrderId}' was not found."));

        if (order.Status != MedicationOrderStatus.Active)
            return Result.Failure<Guid>(Error.Conflict("MedicationAdministration.OrderNotActive", $"Only an Active order can be scheduled (current status: '{order.Status}')."));

        var administration = MedicationAdministration.Create(
            order.PatientId, order.Id, order.MedicationName, request.ScheduledAt, order.Dose, order.Route.ToString());

        await unitOfWork.Repository<MedicationAdministration>().AddAsync(administration, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(administration.Id);
    }
}

public sealed class RecordAdministrationGivenCommandHandler(
    IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordAdministrationGivenCommand, Result>
{
    public async Task<Result> Handle(RecordAdministrationGivenCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var repository = unitOfWork.Repository<MedicationAdministration>();
        var administration = await repository.GetByIdAsync(request.AdministrationId, cancellationToken);

        if (administration is null)
            return Result.Failure(Error.NotFound("MedicationAdministration.NotFound", $"Administration '{request.AdministrationId}' was not found."));

        try
        {
            administration.RecordGiven(currentUser.UserId.Value, dateTimeProvider.UtcNow, request.Notes);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("MedicationAdministration.InvalidStatus", ex.Message));
        }

        repository.Update(administration);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

/// <summary>
/// Follows <c>CorrectLaboratoryResultCommandHandler</c>, which is the same shape one feature over: load the
/// original, let the entity decide whether it may be corrected, add the new row, leave the original alone.
/// </summary>
public sealed class CorrectMedicationAdministrationCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CorrectMedicationAdministrationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CorrectMedicationAdministrationCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<MedicationAdministration>();
        var original = await repository.GetByIdAsync(request.AdministrationId, cancellationToken);

        if (original is null)
        {
            return Result.Failure<Guid>(Error.NotFound(
                "MedicationAdministration.NotFound", $"Administration '{request.AdministrationId}' was not found."));
        }

        MedicationAdministration correction;

        try
        {
            // The entity refuses a Scheduled row -- there is no recorded outcome to correct -- and that is
            // the only rule about who or what may be corrected. It is not restated here.
            correction = original.CreateCorrection();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("MedicationAdministration.InvalidStatus", ex.Message));
        }

        await repository.AddAsync(correction, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(correction.Id);
    }
}

public sealed class RecordAdministrationNotGivenCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordAdministrationNotGivenCommand, Result>
{
    public async Task<Result> Handle(RecordAdministrationNotGivenCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var repository = unitOfWork.Repository<MedicationAdministration>();
        var administration = await repository.GetByIdAsync(request.AdministrationId, cancellationToken);

        if (administration is null)
            return Result.Failure(Error.NotFound("MedicationAdministration.NotFound", $"Administration '{request.AdministrationId}' was not found."));

        // Structured not-given reason (policy §16).
        var reason = request.Reason;
        if (request.ReasonItemId is { } reasonItemId)
        {
            var resolved = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, reasonItemId, "reason-not-administered", cancellationToken);
            if (resolved.IsFailure)
                return Result.Failure(resolved.FirstError);
            reason = resolved.Value;
        }

        if (string.IsNullOrWhiteSpace(reason))
            return Result.Failure(Error.Validation("MedicationAdministration.ReasonRequired", "Either a reason reference or a reason is required."));

        try
        {
            administration.RecordNotGiven(
                request.Status, currentUser.UserId.Value, dateTimeProvider.UtcNow, reason, request.ReasonItemId, request.Notes);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Result.Failure(Error.Conflict("MedicationAdministration.InvalidStatus", ex.Message));
        }

        repository.Update(administration);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
