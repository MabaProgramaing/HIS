using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using VitalSignsEntity = GreenLand.Domain.Entities.Emr.VitalSigns;

namespace GreenLand.Application.Features.Emr.Vitals.Commands.UpdateVitalSigns;

public sealed class UpdateVitalSignsCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<UpdateVitalSignsCommand, Result>
{
    public async Task<Result> Handle(UpdateVitalSignsCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<VitalSignsEntity>();
        var vitalSigns = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (vitalSigns is null)
            return Result.Failure(Error.NotFound("VitalSigns.NotFound", $"Vital signs '{request.Id}' were not found."));

        try
        {
            vitalSigns.UpdateReading(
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
                request.Notes,
                request.IsOnSupplementalOxygen);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("VitalSigns.InvalidReading", ex.Message));
        }

        repository.Update(vitalSigns);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
