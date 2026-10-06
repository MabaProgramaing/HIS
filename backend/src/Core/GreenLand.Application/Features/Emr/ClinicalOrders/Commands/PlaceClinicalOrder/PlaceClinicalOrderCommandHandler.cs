using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PatientBilling;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.ClinicalOrders.Commands.PlaceClinicalOrder;

public sealed class PlaceClinicalOrderCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<PlaceClinicalOrderCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(PlaceClinicalOrderCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var encounterExists = await dbContext.Encounters.AsNoTracking()
            .AnyAsync(e => e.Id == request.EncounterId && e.PatientId == request.PatientId, cancellationToken);

        if (!encounterExists)
            return Result.Failure<Guid>(Error.Validation("ClinicalOrder.InvalidEncounter", "The specified encounter does not exist for this patient."));

        if (request.RelatedDiagnosisId is not null)
        {
            var diagnosisExists = await dbContext.Diagnoses.AsNoTracking()
                .AnyAsync(d => d.Id == request.RelatedDiagnosisId && d.PatientId == request.PatientId, cancellationToken);

            if (!diagnosisExists)
                return Result.Failure<Guid>(Error.Validation("ClinicalOrder.InvalidDiagnosis", "The specified related diagnosis does not exist for this patient."));
        }

        // Structured orderable (policy §12): the definition matching the order type resolves the
        // OrderableName snapshot; the id stays the authoritative relationship.
        var orderableResult = await ClinicalReferenceResolver.ResolveOrderableNameAsync(
            dbContext, request.LabTestDefinitionId, request.RadiologyStudyDefinitionId, request.ProcedureDefinitionId, cancellationToken);

        if (!orderableResult.IsSuccess)
            return Result.Failure<Guid>(orderableResult.FirstError);

        var orderableName = orderableResult.Value;

        var order = ClinicalOrder.Create(
            request.PatientId,
            request.EncounterId,
            request.OrderType,
            request.Priority,
            currentUser.UserId.Value,
            request.ClinicalIndication,
            dateTimeProvider.UtcNow,
            request.RequestedAt,
            request.Instructions,
            request.RelatedDiagnosisId,
            request.LabTestDefinitionId,
            request.RadiologyStudyDefinitionId,
            request.ProcedureDefinitionId,
            orderableName);

        var repository = unitOfWork.Repository<ClinicalOrder>();
        await repository.AddAsync(order, cancellationToken);

        // A priced test, study or procedure is charged with the order, in the same save.
        await VisitCharges.CaptureOrderAsync(dbContext, unitOfWork, order, order.OrderedAt, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(order.Id);
    }
}
