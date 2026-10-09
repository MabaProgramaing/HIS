using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VitalSignsEntity = GreenLand.Domain.Entities.Emr.VitalSigns;

namespace GreenLand.Application.Features.Emr.Vitals.Commands.CorrectVitalSigns;

public sealed class CorrectVitalSignsCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CorrectVitalSignsCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CorrectVitalSignsCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var original = await dbContext.VitalSigns.FirstOrDefaultAsync(v => v.Id == request.Id, cancellationToken);

        if (original is null)
            return Result.Failure<Guid>(EnteredInError.NotFound("VitalSigns", request.Id));

        var reason = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
            dbContext, request.ReasonItemId, EnteredInError.ReasonCatalog, cancellationToken);
        if (reason.IsFailure)
            return Result.Failure<Guid>(reason.FirstError);

        var consciousnessScore = request.ConsciousnessScore;
        if (request.ConsciousnessLevelItemId is { } consciousnessItemId)
        {
            var resolved = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, consciousnessItemId, "consciousness-level", cancellationToken);
            if (resolved.IsFailure)
                return Result.Failure<Guid>(resolved.FirstError);
            consciousnessScore = resolved.Value;
        }

        VitalSignsEntity correction;

        try
        {
            correction = original.CreateCorrection(
                userId,
                request.TemperatureCelsius,
                request.SystolicBloodPressure,
                request.DiastolicBloodPressure,
                request.HeartRate,
                request.RespiratoryRate,
                request.OxygenSaturation,
                request.WeightKg,
                request.HeightCm,
                request.PainScore,
                request.BloodGlucose,
                consciousnessScore,
                request.Notes,
                request.ConsciousnessLevelItemId,
                request.IsOnSupplementalOxygen);

            original.MarkEnteredInError(userId, dateTimeProvider.UtcNow, request.ReasonItemId, reason.Value);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(EnteredInError.AlreadyWithdrawn(ex.Message));
        }

        var repository = unitOfWork.Repository<VitalSignsEntity>();
        repository.Update(original);
        await repository.AddAsync(correction, cancellationToken);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException)
        {
            return Result.Failure<Guid>(EnteredInError.AlreadyWithdrawn("This reading was corrected at the same time by someone else."));
        }

        return Result.Success(correction.Id);
    }
}

public sealed class MarkVitalSignsEnteredInErrorCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<MarkVitalSignsEnteredInErrorCommand, Result>
{
    public async Task<Result> Handle(MarkVitalSignsEnteredInErrorCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var reading = await dbContext.VitalSigns.FirstOrDefaultAsync(v => v.Id == request.Id, cancellationToken);

        if (reading is null)
            return Result.Failure(EnteredInError.NotFound("VitalSigns", request.Id));

        var reason = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
            dbContext, request.ReasonItemId, EnteredInError.ReasonCatalog, cancellationToken);
        if (reason.IsFailure)
            return Result.Failure(reason.FirstError);

        try
        {
            reading.MarkEnteredInError(userId, dateTimeProvider.UtcNow, request.ReasonItemId, reason.Value);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(EnteredInError.AlreadyWithdrawn(ex.Message));
        }

        unitOfWork.Repository<VitalSignsEntity>().Update(reading);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
