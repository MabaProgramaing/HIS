using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.MedicationReconciliations.Commands.PerformMedicationReconciliation;

public sealed class PerformMedicationReconciliationCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<PerformMedicationReconciliationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(PerformMedicationReconciliationCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var medicationOrderExists = await dbContext.MedicationOrders.AsNoTracking()
            .AnyAsync(m => m.Id == request.MedicationOrderId && m.PatientId == request.PatientId, cancellationToken);

        if (!medicationOrderExists)
            return Result.Failure<Guid>(Error.Validation("MedicationReconciliation.InvalidMedicationOrder", "The specified medication order does not exist for this patient."));

        var reconciliation = MedicationReconciliation.Create(
            request.PatientId,
            request.EncounterId,
            request.MedicationOrderId,
            request.TransitionType,
            request.Classification,
            currentUser.UserId.Value,
            dateTimeProvider.UtcNow,
            request.Notes);

        var repository = unitOfWork.Repository<MedicationReconciliation>();
        await repository.AddAsync(reconciliation, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(reconciliation.Id);
    }
}
