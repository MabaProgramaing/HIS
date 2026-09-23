using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Pickup;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record DispenseHandoverDto(
    Guid Id,
    Guid DispenseId,
    Guid PatientId,
    HandoverRecipientKind RecipientKind,
    string RecipientName,
    Guid? IdentificationTypeItemId,
    string? IdentificationTypeName,
    string? IdentificationReference,
    Guid? RelationshipItemId,
    string? RelationshipName,
    string? SignatureDocumentReference,
    DateTimeOffset HandedOverAt,
    Guid HandedOverByUserId,
    string HandedOverByName,
    string? Notes);

// ---- Record the hand-over --------------------------------------------------------------------

/// <summary>
/// The counter hand-over (spec §13; HIS-084): the medicine goes with a person, and this is the
/// record of which person, how they were identified and what they signed.
///
/// Where the facility's counselling policy blocks, this is where it bites. Not the finalize: the
/// stock has to be off the shelf and in a bag before anyone counsels over it, and refusing the
/// earlier step would leave the supply neither on the shelf nor with the patient. A counselling
/// <em>refusal</em> satisfies the block, which is exactly why refusals are modelled.
/// </summary>
public sealed record RecordHandoverCommand(
    Guid DispenseId,
    HandoverRecipientKind RecipientKind,
    string RecipientName,
    Guid? IdentificationTypeItemId = null,
    string? IdentificationReference = null,
    Guid? RelationshipItemId = null,
    string? SignatureDocumentReference = null,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    /// <summary>The coded ways a person at the counter may be identified.</summary>
    public const string IdentificationCatalog = "identification-type";

    /// <summary>How the person collecting is related to the patient.</summary>
    public const string RelationshipCatalog = "patient-relationship";

    public string PermissionCode => "pharmacy:pickup:handover";

    public string EntityName => "DispenseHandover";

    public string? EntityId => DispenseId.ToString();

    public string? Summary => $"Dispense {DispenseId} handed over to {RecipientKind}";
}

public sealed class RecordHandoverCommandValidator : AbstractValidator<RecordHandoverCommand>
{
    public RecordHandoverCommandValidator()
    {
        RuleFor(x => x.DispenseId).NotEmpty();
        RuleFor(x => x.RecipientKind).IsInEnum();
        RuleFor(x => x.RecipientName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.IdentificationReference).MaximumLength(100);
        RuleFor(x => x.SignatureDocumentReference).MaximumLength(200);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

public sealed class RecordHandoverCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    ICounselingPolicyResolver counselingPolicies,
    ICurrentUserService currentUser,
    IDateTimeProvider clock) : IRequestHandler<RecordHandoverCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordHandoverCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } staffId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var dispense = await dbContext.Dispenses.FirstOrDefaultAsync(d => d.Id == request.DispenseId, cancellationToken);

        if (dispense is null)
            return Result.Failure<Guid>(Error.NotFound("Dispense.NotFound", "The requested dispense does not exist."));

        if (await dbContext.DispenseHandovers.AsNoTracking().AnyAsync(h => h.DispenseId == dispense.Id, cancellationToken))
            return Result.Failure<Guid>(Error.Conflict("Handover.AlreadyRecorded", "This dispense has already been handed over."));

        if (request.IdentificationTypeItemId is { } identificationId
            && !await IsInCatalogAsync(identificationId, RecordHandoverCommand.IdentificationCatalog, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Validation(
                "Handover.InvalidIdentificationType", "Choose the identification type from the catalogue."));
        }

        if (request.RelationshipItemId is { } relationshipId
            && !await IsInCatalogAsync(relationshipId, RecordHandoverCommand.RelationshipCatalog, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Validation(
                "Handover.InvalidRelationship", "Choose the relationship from the catalogue."));
        }

        var (counselingRequired, _, policy) = await CounselingRequirement.EvaluateAsync(
            dbContext, counselingPolicies, dispense.Id, cancellationToken);

        if (counselingRequired && policy.BlocksHandover)
        {
            var counseled = await dbContext.CounselingRecords.AsNoTracking()
                .AnyAsync(c => c.DispenseId == dispense.Id, cancellationToken);

            if (!counseled)
            {
                return Result.Failure<Guid>(Error.Conflict(
                    "Handover.CounselingRequired",
                    "This dispense needs counselling before it is handed over. Record the counselling, or record that the patient declined it."));
            }
        }

        DispenseHandover handover;

        try
        {
            handover = DispenseHandover.Create(
                dispense.Id,
                dispense.PatientId,
                request.RecipientKind,
                request.RecipientName,
                clock.UtcNow,
                staffId,
                request.IdentificationTypeItemId,
                request.IdentificationReference,
                request.RelationshipItemId,
                request.SignatureDocumentReference,
                request.Notes);

            dispense.MarkHandedOverToPatient(clock.UtcNow, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Handover.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("Handover.NotDeliverable", ex.Message));
        }

        dbContext.DispenseHandovers.Add(handover);

        // The waiting-area board drops the ticket the moment it is collected.
        var ticket = await dbContext.PickupTickets
            .FirstOrDefaultAsync(t => t.PharmacyOrderId == dispense.PharmacyOrderId, cancellationToken);

        ticket?.Collect(clock.UtcNow);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(handover.Id);
    }

    private Task<bool> IsInCatalogAsync(Guid itemId, string catalogCode, CancellationToken cancellationToken) =>
        dbContext.ClinicalCatalogItems.AsNoTracking()
            .AnyAsync(
                i => i.Id == itemId && i.IsActive
                     && dbContext.ClinicalCatalogs.Any(c => c.Id == i.CatalogId && c.Code == catalogCode),
                cancellationToken);
}

public sealed record GetHandoverQuery(Guid DispenseId) : IQuery<Result<DispenseHandoverDto?>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:pickup:read";
}

public sealed class GetHandoverQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetHandoverQuery, Result<DispenseHandoverDto?>>
{
    public async Task<Result<DispenseHandoverDto?>> Handle(GetHandoverQuery request, CancellationToken cancellationToken)
    {
        var row = await dbContext.DispenseHandovers.AsNoTracking()
            .Where(h => h.DispenseId == request.DispenseId)
            .Select(h => new
            {
                Handover = h,
                IdentificationName = h.IdentificationTypeItemId == null
                    ? null
                    : dbContext.ClinicalCatalogItems.Where(i => i.Id == h.IdentificationTypeItemId).Select(i => i.NameEn).FirstOrDefault(),
                RelationshipName = h.RelationshipItemId == null
                    ? null
                    : dbContext.ClinicalCatalogItems.Where(i => i.Id == h.RelationshipItemId).Select(i => i.NameEn).FirstOrDefault(),
                StaffName = dbContext.AppUsers.Where(u => u.Id == h.HandedOverByUserId)
                    .Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault(),
            })
            .FirstOrDefaultAsync(cancellationToken);

        return Result.Success(row is null
            ? null
            : new DispenseHandoverDto(
                row.Handover.Id,
                row.Handover.DispenseId,
                row.Handover.PatientId,
                row.Handover.RecipientKind,
                row.Handover.RecipientName,
                row.Handover.IdentificationTypeItemId,
                row.IdentificationName,
                row.Handover.IdentificationReference,
                row.Handover.RelationshipItemId,
                row.RelationshipName,
                row.Handover.SignatureDocumentReference,
                row.Handover.HandedOverAt,
                row.Handover.HandedOverByUserId,
                row.StaffName ?? string.Empty,
                row.Handover.Notes));
    }
}
