using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.ColdChain;

public sealed record ColdChainHandoffDto(
    Guid Id,
    Guid DispenseId,
    string DispenseNumber,
    Guid PharmacyLocationId,
    Guid PatientId,
    string PatientName,
    ColdChainPackaging Packaging,
    int MinutesOutOfStorage,
    int? MaxTransitMinutes,
    bool ExceedsTransitAllowance,
    bool CounselingProvided,
    Guid HandedOverByUserId,
    string? HandedOverByName,
    DateTimeOffset HandedOverAt,
    string? Notes);

// ---- Recording the hand-off ----------------------------------------------------------------------

public sealed record RecordColdChainHandoffCommand(
    Guid DispenseId,
    ColdChainPackaging Packaging,
    int MinutesOutOfStorage,
    bool CounselingProvided,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:dispensing:deliver";

    public string EntityName => "ColdChainHandoff";
}

public sealed class RecordColdChainHandoffCommandValidator : AbstractValidator<RecordColdChainHandoffCommand>
{
    public RecordColdChainHandoffCommandValidator()
    {
        RuleFor(x => x.DispenseId).NotEmpty();
        RuleFor(x => x.MinutesOutOfStorage).InclusiveBetween(0, 1440);
        RuleFor(x => x.CounselingProvided).Equal(true)
            .WithMessage("A cold-chain product cannot be handed over without counselling the patient.");
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

/// <summary>
/// Records the moment the hospital's control of the chain ends (spec §37): how the medicine was
/// packed, how long it had been out of the fridge, and that the patient was told what to do with it.
///
/// The transit allowance comes from the medication itself, not from the person typing: it is the
/// product's own tolerance, and recording it here is what makes "was it still good when they got
/// home" answerable later.
/// </summary>
public sealed class RecordColdChainHandoffCommandHandler(
    IApplicationDbContext dbContext,
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUserService,
    IDateTimeProvider clock)
    : IRequestHandler<RecordColdChainHandoffCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordColdChainHandoffCommand request, CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Validation("ColdChain.NoUser", "A hand-off must be recorded by a signed-in user."));

        var dispense = await dbContext.Dispenses.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == request.DispenseId, cancellationToken);

        if (dispense is null)
            return Result.Failure<Guid>(Error.NotFound("Dispense.NotFound", "That dispense no longer exists."));

        var existing = await dbContext.ColdChainHandoffs.AsNoTracking()
            .AnyAsync(h => h.DispenseId == request.DispenseId, cancellationToken);

        if (existing)
            return Result.Failure<Guid>(Error.Conflict("ColdChain.HandoffAlreadyRecorded", "That dispense already has a cold-chain hand-off."));

        var maxTransitMinutes = await ColdChainRules.MaxTransitMinutesAsync(dbContext, request.DispenseId, cancellationToken);

        ColdChainHandoff handoff;

        try
        {
            handoff = ColdChainHandoff.Record(
                dispense.Id, dispense.PharmacyLocationId, dispense.PatientId, request.Packaging,
                request.MinutesOutOfStorage, maxTransitMinutes, request.CounselingProvided,
                userId, clock.UtcNow, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("ColdChain.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("ColdChain.CounselingRequired", ex.Message));
        }

        dbContext.ColdChainHandoffs.Add(handoff);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(handoff.Id);
    }
}

// ---- Reading -------------------------------------------------------------------------------------

public sealed record ColdChainHandoffsQuery(Guid? DispenseId = null, Guid? PatientId = null, int Limit = 100)
    : IQuery<Result<IReadOnlyList<ColdChainHandoffDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:cold-chain:read";
}

public sealed class ColdChainHandoffsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ColdChainHandoffsQuery, Result<IReadOnlyList<ColdChainHandoffDto>>>
{
    public async Task<Result<IReadOnlyList<ColdChainHandoffDto>>> Handle(
        ColdChainHandoffsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ColdChainHandoffs.AsNoTracking();

        if (request.DispenseId is { } dispenseId)
            query = query.Where(h => h.DispenseId == dispenseId);

        if (request.PatientId is { } patientId)
            query = query.Where(h => h.PatientId == patientId);

        var rows = await (
            from handoff in query
            join dispense in dbContext.Dispenses.AsNoTracking() on handoff.DispenseId equals dispense.Id
            join patient in dbContext.Patients.AsNoTracking() on handoff.PatientId equals patient.Id
            select new { handoff, dispense.Number, PatientName = patient.Name })
            .Take(request.Limit <= 0 ? 100 : request.Limit)
            .ToListAsync(cancellationToken);

        var userIds = rows.Select(r => r.handoff.HandedOverByUserId).Distinct().ToList();
        var users = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Name.FullName, cancellationToken);

        var dtos = rows
            .OrderByDescending(r => r.handoff.HandedOverAt)
            .Select(r => new ColdChainHandoffDto(
                r.handoff.Id,
                r.handoff.DispenseId,
                r.Number,
                r.handoff.PharmacyLocationId,
                r.handoff.PatientId,
                r.PatientName.FullName,
                r.handoff.Packaging,
                r.handoff.MinutesOutOfStorage,
                r.handoff.MaxTransitMinutes,
                r.handoff.ExceedsTransitAllowance,
                r.handoff.CounselingProvided,
                r.handoff.HandedOverByUserId,
                users.GetValueOrDefault(r.handoff.HandedOverByUserId),
                r.handoff.HandedOverAt,
                r.handoff.Notes))
            .ToList();

        return Result.Success<IReadOnlyList<ColdChainHandoffDto>>(dtos);
    }
}

/// <summary>
/// The two questions the dispensing pipeline asks about cold chain (spec §37; HIS-080): does this
/// dispense need a hand-off record, and what transit allowance applies. Kept here so the finalize
/// handler and the hand-off command cannot disagree.
/// </summary>
public static class ColdChainRules
{
    /// <summary>
    /// True when a refrigerated product is going out of an outpatient-facing pharmacy — the case
    /// where the chain leaves the hospital's control. An inpatient dispense stays inside it.
    /// </summary>
    public static async Task<bool> RequiresHandoffAsync(
        IApplicationDbContext dbContext,
        Guid pharmacyLocationId,
        IReadOnlyCollection<Guid> medicationProductIds,
        CancellationToken cancellationToken)
    {
        if (medicationProductIds.Count == 0)
            return false;

        var serviceType = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.Id == pharmacyLocationId)
            .Select(l => (PharmacyServiceType?)l.ServiceType)
            .FirstOrDefaultAsync(cancellationToken);

        // Outpatient is where the medicine goes home with someone. An inpatient, theatre or ward
        // dispense stays inside the hospital's own chain and is covered by the storage it moves into.
        if (serviceType is not PharmacyServiceType.Outpatient)
            return false;

        var ids = medicationProductIds.Distinct().ToList();

        return await (
            from product in dbContext.MedicationProducts.AsNoTracking()
            join concept in dbContext.MedicationConcepts.AsNoTracking() on product.MedicationConceptId equals concept.Id
            where ids.Contains(product.Id) && concept.RequiresRefrigeration
            select product.Id)
            .AnyAsync(cancellationToken);
    }

    /// <summary>The shortest transit allowance among the dispense's refrigerated products; null when none states one.</summary>
    public static async Task<int?> MaxTransitMinutesAsync(
        IApplicationDbContext dbContext, Guid dispenseId, CancellationToken cancellationToken)
    {
        var minutes = await (
            from line in dbContext.DispenseLines.AsNoTracking()
            join concept in dbContext.MedicationConcepts.AsNoTracking() on line.MedicationConceptId equals concept.Id
            where line.DispenseId == dispenseId && concept.RequiresRefrigeration && concept.MaxTransitMinutes != null
            select concept.MaxTransitMinutes!.Value)
            .ToListAsync(cancellationToken);

        return minutes.Count == 0 ? null : minutes.Min();
    }
}
