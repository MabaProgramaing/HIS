using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VitalSignsEntity = GreenLand.Domain.Entities.Emr.VitalSigns;

namespace GreenLand.Application.Features.Emr.Vitals.Commands.RecordVitalSigns;

public sealed class RecordVitalSignsCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordVitalSignsCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordVitalSignsCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var encounterExists = await dbContext.Encounters.AsNoTracking()
            .AnyAsync(e => e.Id == request.EncounterId && e.PatientId == request.PatientId, cancellationToken);

        if (!encounterExists)
            return Result.Failure<Guid>(Error.Validation("VitalSigns.InvalidEncounter", "The specified encounter does not exist for this patient."));

        var vitalSigns = VitalSignsEntity.Create(
            request.PatientId,
            request.EncounterId,
            currentUser.UserId.Value,
            dateTimeProvider.UtcNow,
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
            request.ConsciousnessScore,
            request.Notes);

        var repository = unitOfWork.Repository<VitalSignsEntity>();
        await repository.AddAsync(vitalSigns, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(vitalSigns.Id);
    }
}
