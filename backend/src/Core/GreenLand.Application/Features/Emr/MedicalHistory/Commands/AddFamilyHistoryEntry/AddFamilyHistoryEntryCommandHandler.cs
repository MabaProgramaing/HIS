using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.MedicalHistory.Commands.AddFamilyHistoryEntry;

public sealed class AddFamilyHistoryEntryCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<AddFamilyHistoryEntryCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddFamilyHistoryEntryCommand request, CancellationToken cancellationToken)
    {
        var patientExists = await dbContext.Patients.AsNoTracking()
            .AnyAsync(p => p.Id == request.PatientId, cancellationToken);

        if (!patientExists)
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        // Structured entry (policy §12/§16): coded relationship + catalog diagnosis resolve the
        // text snapshots; free text remains valid for legacy/uncataloged values.
        var relationship = request.Relationship;
        if (request.RelationshipItemId is { } relationshipItemId)
        {
            var resolvedRelationship = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, relationshipItemId, "relationship", cancellationToken);
            if (resolvedRelationship.IsFailure)
                return Result.Failure<Guid>(resolvedRelationship.FirstError);
            relationship = resolvedRelationship.Value;
        }

        if (string.IsNullOrWhiteSpace(relationship))
            return Result.Failure<Guid>(Error.Validation(
                "MedicalHistory.RelationshipRequired", "Either a relationship reference or a relationship is required."));

        ClinicalCode? code;
        var condition = request.Condition;
        if (request.DiagnosisDefinitionId is { } definitionId)
        {
            var resolved = await ClinicalReferenceResolver.ResolveDiagnosisCodeAsync(dbContext, definitionId, cancellationToken);
            if (resolved.IsFailure)
                return Result.Failure<Guid>(resolved.FirstError);
            code = resolved.Value;
            condition = string.IsNullOrWhiteSpace(condition) ? code.Display : condition;
        }
        else
        {
            code = string.IsNullOrWhiteSpace(request.CodeSystem)
                ? null
                : ClinicalCode.Create(request.CodeSystem, request.Code!, request.CodeDisplay!);
        }

        if (string.IsNullOrWhiteSpace(condition))
            return Result.Failure<Guid>(Error.Validation(
                "MedicalHistory.ConditionRequired", "Either a diagnosis reference or a condition is required."));

        var entry = FamilyHistoryEntry.Create(
            request.PatientId, relationship, condition, code, request.AgeOfOnset, request.Notes,
            request.RelationshipItemId, request.DiagnosisDefinitionId);

        var repository = unitOfWork.Repository<FamilyHistoryEntry>();
        await repository.AddAsync(entry, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(entry.Id);
    }
}
