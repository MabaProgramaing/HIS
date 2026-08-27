using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.MedicationOrders.Commands.PrescribeMedication;

public sealed class PrescribeMedicationCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<PrescribeMedicationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(PrescribeMedicationCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var encounterExists = await dbContext.Encounters.AsNoTracking()
            .AnyAsync(e => e.Id == request.EncounterId && e.PatientId == request.PatientId, cancellationToken);

        if (!encounterExists)
            return Result.Failure<Guid>(Error.Validation("MedicationOrder.InvalidEncounter", "The specified encounter does not exist for this patient."));

        // Structured prescribing (policy §11): the medication definition resolves the name/
        // generic/strength snapshots; the definition id stays the authoritative relationship.
        var medicationName = request.MedicationName;
        var genericName = request.GenericName;
        var strength = request.Strength;
        if (request.MedicationDefinitionId is { } medicationDefinitionId)
        {
            var definition = await dbContext.MedicationDefinitions.AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == medicationDefinitionId && m.IsActive, cancellationToken);
            if (definition is null)
                return Result.Failure<Guid>(Error.Validation(
                    "MedicationOrder.InvalidMedication", "The selected medication is not an active catalog entry."));

            medicationName = definition.NameEn;
            genericName ??= definition.GenericName;
            strength ??= definition.Strength;
        }

        MedicationOrder order;

        try
        {
            order = MedicationOrder.Create(
                request.PatientId,
                request.EncounterId,
                medicationName!,
                request.Dose,
                request.Route,
                request.Frequency,
                request.StartDate,
                currentUser.UserId.Value,
                request.Source,
                genericName,
                request.Brand,
                strength,
                request.Duration,
                request.Timing,
                request.EndDate,
                request.Indication,
                request.Instructions,
                request.MedicationDefinitionId,
                request.DoseValue,
                request.DoseUnitItemId,
                request.FrequencyItemId,
                request.DurationDays,
                request.IndicationDiagnosisId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("MedicationOrder.InvalidRequest", ex.Message));
        }

        var repository = unitOfWork.Repository<MedicationOrder>();
        await repository.AddAsync(order, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(order.Id);
    }
}
