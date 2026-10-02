using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.AnatomicalFindings.Commands.RecordAnatomicalFinding;

public sealed class RecordAnatomicalFindingCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<RecordAnatomicalFindingCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordAnatomicalFindingCommand request, CancellationToken cancellationToken)
    {
        var patientExists = await dbContext.Patients.AsNoTracking()
            .AnyAsync(p => p.Id == request.PatientId, cancellationToken);

        if (!patientExists)
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        var structure = await dbContext.AnatomicalStructures.AsNoTracking()
            .Where(s => s.Id == request.AnatomicalStructureId)
            .Select(s => new { s.SupportsLaterality })
            .FirstOrDefaultAsync(cancellationToken);

        if (structure is null)
            return Result.Failure<Guid>(Error.Validation("AnatomicalFinding.InvalidStructure", "The specified anatomical structure does not exist."));

        if (!structure.SupportsLaterality && request.Laterality is not Laterality.NotApplicable)
            return Result.Failure<Guid>(Error.Validation(
                "AnatomicalFinding.InvalidLaterality", "This anatomical structure does not support laterality; use NotApplicable."));

        if (request.EncounterId is not null)
        {
            var encounterExists = await dbContext.Encounters.AsNoTracking()
                .AnyAsync(e => e.Id == request.EncounterId && e.PatientId == request.PatientId, cancellationToken);

            if (!encounterExists)
                return Result.Failure<Guid>(Error.Validation("AnatomicalFinding.InvalidEncounter", "The specified encounter does not exist for this patient."));
        }

        if (request.RangeOfMotionItemId is { } rangeOfMotionItemId)
        {
            var rangeOfMotion = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, rangeOfMotionItemId, "range-of-motion", cancellationToken);

            if (rangeOfMotion.IsFailure)
                return Result.Failure<Guid>(rangeOfMotion.Errors);
        }

        var code = string.IsNullOrWhiteSpace(request.CodeSystem)
            ? null
            : ClinicalCode.Create(request.CodeSystem, request.Code!, request.CodeDisplay!);

        var finding = AnatomicalFinding.Create(
            request.PatientId,
            request.AnatomicalStructureId,
            request.Laterality,
            request.FindingCategory,
            request.FindingType,
            request.Description,
            request.Severity,
            request.VerificationStatus,
            request.EncounterId,
            request.Position,
            request.Surface,
            request.Depth,
            request.ClinicianNotes,
            code,
            request.OnsetDate,
            currentUser.UserId,
            request.FindingTypeItemId,
            request.PainScore,
            request.Swelling,
            request.RangeOfMotionItemId);

        var repository = unitOfWork.Repository<AnatomicalFinding>();
        await repository.AddAsync(finding, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(finding.Id);
    }
}
