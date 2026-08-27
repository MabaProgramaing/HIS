using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Triage.Commands.RecordTriage;

public sealed class RecordTriageCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordTriageCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordTriageCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var encounterExists = await dbContext.Encounters.AsNoTracking()
            .AnyAsync(e => e.Id == request.EncounterId && e.PatientId == request.PatientId, cancellationToken);

        if (!encounterExists)
            return Result.Failure<Guid>(Error.Validation("Triage.InvalidEncounter", "The specified encounter does not exist for this patient."));

        // Structured complaint + consciousness (policy §16).
        var presentingComplaint = request.PresentingComplaint;
        if (request.PresentingComplaintItemId is { } complaintItemId)
        {
            var resolved = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, complaintItemId, "symptom", cancellationToken);
            if (resolved.IsFailure)
                return Result.Failure<Guid>(resolved.FirstError);
            presentingComplaint = resolved.Value;
        }

        if (string.IsNullOrWhiteSpace(presentingComplaint))
            return Result.Failure<Guid>(Error.Validation("Triage.ComplaintRequired", "Either a complaint reference or a presenting complaint is required."));

        var consciousnessLevel = request.ConsciousnessLevel;
        if (request.ConsciousnessLevelItemId is { } consciousnessItemId)
        {
            var resolved = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, consciousnessItemId, "consciousness-level", cancellationToken);
            if (resolved.IsFailure)
                return Result.Failure<Guid>(resolved.FirstError);
            consciousnessLevel = resolved.Value;
        }

        TriageAssessment triage;

        try
        {
            triage = TriageAssessment.Create(
                request.PatientId,
                request.EncounterId,
                request.AcuityLevel,
                presentingComplaint,
                currentUser.UserId.Value,
                dateTimeProvider.UtcNow,
                request.PresentingComplaintItemId,
                request.PainScore,
                request.ConsciousnessLevelItemId,
                consciousnessLevel,
                request.ImmediateRisks,
                request.IsolationRequired,
                request.IsolationReason,
                request.VitalSignsId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Triage.InvalidRequest", ex.Message));
        }

        await unitOfWork.Repository<TriageAssessment>().AddAsync(triage, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(triage.Id);
    }
}
