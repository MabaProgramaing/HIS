using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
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
        string? orderableName = null;
        if (request.LabTestDefinitionId is { } labTestId)
        {
            var name = await dbContext.LabTestDefinitions.AsNoTracking()
                .Where(d => d.Id == labTestId && d.IsActive).Select(d => d.NameEn)
                .FirstOrDefaultAsync(cancellationToken);
            if (name is null)
                return Result.Failure<Guid>(Error.Validation("ClinicalOrder.InvalidOrderable", "The selected lab test is not an active catalog entry."));
            orderableName = name;
        }
        else if (request.RadiologyStudyDefinitionId is { } studyId)
        {
            var name = await dbContext.RadiologyStudyDefinitions.AsNoTracking()
                .Where(d => d.Id == studyId && d.IsActive).Select(d => d.NameEn)
                .FirstOrDefaultAsync(cancellationToken);
            if (name is null)
                return Result.Failure<Guid>(Error.Validation("ClinicalOrder.InvalidOrderable", "The selected radiology study is not an active catalog entry."));
            orderableName = name;
        }
        else if (request.ProcedureDefinitionId is { } procedureId)
        {
            var name = await dbContext.ProcedureDefinitions.AsNoTracking()
                .Where(d => d.Id == procedureId && d.IsActive).Select(d => d.NameEn)
                .FirstOrDefaultAsync(cancellationToken);
            if (name is null)
                return Result.Failure<Guid>(Error.Validation("ClinicalOrder.InvalidOrderable", "The selected procedure is not an active catalog entry."));
            orderableName = name;
        }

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
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(order.Id);
    }
}
