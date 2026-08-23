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

        MedicationOrder order;

        try
        {
            order = MedicationOrder.Create(
                request.PatientId,
                request.EncounterId,
                request.MedicationName,
                request.Dose,
                request.Route,
                request.Frequency,
                request.StartDate,
                currentUser.UserId.Value,
                request.Source,
                request.GenericName,
                request.Brand,
                request.Strength,
                request.Duration,
                request.Timing,
                request.EndDate,
                request.Indication,
                request.Instructions);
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
