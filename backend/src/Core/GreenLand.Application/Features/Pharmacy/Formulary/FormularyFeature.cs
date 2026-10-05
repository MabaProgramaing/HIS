using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Formulary;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record FormularyRestrictionDto(
    Guid Id,
    FormularyRestrictionType RestrictionType,
    Guid? SpecialtyItemId,
    string? SpecialtyName,
    Guid? IndicationDiagnosisId,
    string? IndicationName,
    Guid? PharmacyLocationId,
    string? PharmacyLocationName,
    string? RequiredPrivilegeCode,
    Guid? PatientTypeItemId,
    string? PatientTypeName,
    int? MinimumAgeYears,
    int? MaximumAgeYears,
    string? Notes,
    bool IsActive);

public sealed record FormularyEntryDto(
    Guid Id,
    Guid MedicationConceptId,
    string MedicationCode,
    string MedicationGenericName,
    string? MedicationStrength,
    FormularyStatus Status,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    int Version,
    Guid? SupersedesEntryId,
    bool RequiresApproval,
    DateOnly? ReviewDate,
    string? DecisionReference,
    string? RationaleNotes,
    Guid? DecidedByUserId,
    DateOnly? DecidedOn,
    bool IsInForce,
    IReadOnlyList<FormularyRestrictionDto> Restrictions);

// ---- Queries ---------------------------------------------------------------------------------

/// <summary>
/// The formulary decision history for one medication, newest version first (spec §6). Returns every
/// version, not just the current one -- a verification recorded last year has to be explainable
/// against the status that was in force then.
/// </summary>
public sealed record GetFormularyHistoryQuery(Guid MedicationConceptId)
    : IQuery<Result<IReadOnlyList<FormularyEntryDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:formulary:read";
}

/// <summary>Formulary browser across medications, filtered by the status in force on the given date.</summary>
public sealed record ListFormularyQuery(
    string? Search = null,
    FormularyStatus? Status = null,
    bool? RequiresApproval = null,
    DateOnly? AsOf = null,
    int Limit = 100) : IQuery<Result<IReadOnlyList<FormularyEntryDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:formulary:read";
}

internal static class FormularyReader
{
    /// <summary>
    /// Loads entries with their restrictions and resolves the reference labels in one round trip.
    /// The restriction labels come from several masters, so they are resolved after materializing
    /// rather than with a join chain that would multiply rows.
    /// </summary>
    internal static async Task<IReadOnlyList<FormularyEntryDto>> ToDtosAsync(
        IApplicationDbContext dbContext, IReadOnlyList<FormularyEntry> entries, DateOnly asOf,
        CancellationToken cancellationToken)
    {
        if (entries.Count == 0)
            return [];

        var conceptIds = entries.Select(e => e.MedicationConceptId).Distinct().ToList();
        var concepts = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => conceptIds.Contains(c.Id))
            .Select(c => new { c.Id, c.Code, c.GenericNameEn, c.StrengthDisplay })
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        var restrictions = entries.SelectMany(e => e.Restrictions).ToList();

        var catalogIds = restrictions
            .SelectMany(r => new[] { r.SpecialtyItemId, r.PatientTypeItemId })
            .Where(id => id is not null).Select(id => id!.Value).Distinct().ToList();

        var catalogNames = catalogIds.Count == 0
            ? []
            : await dbContext.ClinicalCatalogItems.AsNoTracking()
                .Where(i => catalogIds.Contains(i.Id))
                .ToDictionaryAsync(i => i.Id, i => i.NameEn, cancellationToken);

        var diagnosisIds = restrictions
            .Where(r => r.IndicationDiagnosisId is not null)
            .Select(r => r.IndicationDiagnosisId!.Value).Distinct().ToList();

        var diagnosisNames = diagnosisIds.Count == 0
            ? []
            : await dbContext.DiagnosisDefinitions.AsNoTracking()
                .Where(d => diagnosisIds.Contains(d.Id))
                .ToDictionaryAsync(d => d.Id, d => d.NameEn, cancellationToken);

        var locationIds = restrictions
            .Where(r => r.PharmacyLocationId is not null)
            .Select(r => r.PharmacyLocationId!.Value).Distinct().ToList();

        var locationNames = locationIds.Count == 0
            ? []
            : await dbContext.PharmacyLocations.AsNoTracking()
                .Where(l => locationIds.Contains(l.Id))
                .ToDictionaryAsync(l => l.Id, l => l.NameEn, cancellationToken);

        string? CatalogName(Guid? id) => id is { } v && catalogNames.TryGetValue(v, out var n) ? n : null;

        return entries.Select(entry =>
        {
            var concept = concepts.GetValueOrDefault(entry.MedicationConceptId);

            return new FormularyEntryDto(
                entry.Id,
                entry.MedicationConceptId,
                concept?.Code ?? string.Empty,
                concept?.GenericNameEn ?? string.Empty,
                concept?.StrengthDisplay,
                entry.Status,
                entry.EffectiveFrom,
                entry.EffectiveTo,
                entry.Version,
                entry.SupersedesEntryId,
                entry.RequiresApproval,
                entry.ReviewDate,
                entry.DecisionReference,
                entry.RationaleNotes,
                entry.DecidedByUserId,
                entry.DecidedOn,
                entry.IsInForceOn(asOf),
                entry.Restrictions.Select(r => new FormularyRestrictionDto(
                    r.Id,
                    r.RestrictionType,
                    r.SpecialtyItemId,
                    CatalogName(r.SpecialtyItemId),
                    r.IndicationDiagnosisId,
                    r.IndicationDiagnosisId is { } d && diagnosisNames.TryGetValue(d, out var dn) ? dn : null,
                    r.PharmacyLocationId,
                    r.PharmacyLocationId is { } l && locationNames.TryGetValue(l, out var ln) ? ln : null,
                    r.RequiredPrivilegeCode,
                    r.PatientTypeItemId,
                    CatalogName(r.PatientTypeItemId),
                    r.MinimumAgeYears,
                    r.MaximumAgeYears,
                    r.Notes,
                    r.IsActive)).ToList());
        }).ToList();
    }
}

public sealed class GetFormularyHistoryQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<GetFormularyHistoryQuery, Result<IReadOnlyList<FormularyEntryDto>>>
{
    public async Task<Result<IReadOnlyList<FormularyEntryDto>>> Handle(
        GetFormularyHistoryQuery request, CancellationToken cancellationToken)
    {
        var entries = await dbContext.FormularyEntries.AsNoTracking()
            .Include(e => e.Restrictions)
            .Where(e => e.MedicationConceptId == request.MedicationConceptId)
            .OrderByDescending(e => e.Version)
            .ToListAsync(cancellationToken);

        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var dtos = await FormularyReader.ToDtosAsync(dbContext, entries, today, cancellationToken);

        return Result.Success(dtos);
    }
}

public sealed class ListFormularyQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<ListFormularyQuery, Result<IReadOnlyList<FormularyEntryDto>>>
{
    public async Task<Result<IReadOnlyList<FormularyEntryDto>>> Handle(
        ListFormularyQuery request, CancellationToken cancellationToken)
    {
        var asOf = request.AsOf ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        var query = dbContext.FormularyEntries.AsNoTracking()
            .Include(e => e.Restrictions)
            .Where(e => e.EffectiveFrom <= asOf && (e.EffectiveTo == null || e.EffectiveTo >= asOf));

        if (request.Status is { } status)
            query = query.Where(e => e.Status == status);

        if (request.RequiresApproval is { } requiresApproval)
            query = query.Where(e => e.RequiresApproval == requiresApproval);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(e => dbContext.MedicationConcepts.Any(c =>
                c.Id == e.MedicationConceptId
                && (c.Code.ToLower().Contains(term)
                    || c.GenericNameEn.ToLower().Contains(term)
                    || (c.GenericNameAr != null && c.GenericNameAr.ToLower().Contains(term)))));
        }

        var entries = await query
            .OrderByDescending(e => e.EffectiveFrom)
            .Take(Math.Clamp(request.Limit, 1, 500))
            .ToListAsync(cancellationToken);

        var dtos = await FormularyReader.ToDtosAsync(dbContext, entries, asOf, cancellationToken);

        return Result.Success(dtos);
    }
}

// ---- Record a decision -----------------------------------------------------------------------

public sealed record FormularyRestrictionInput(
    FormularyRestrictionType RestrictionType,
    Guid? SpecialtyItemId = null,
    Guid? IndicationDiagnosisId = null,
    Guid? PharmacyLocationId = null,
    string? RequiredPrivilegeCode = null,
    Guid? PatientTypeItemId = null,
    int? MinimumAgeYears = null,
    int? MaximumAgeYears = null,
    string? Notes = null);

/// <summary>
/// Records a formulary decision (spec §6). Never edits the status of an existing entry: if a
/// decision is already in force for the medication, this writes a new version and closes the old
/// one the day before, so the historical status that governed earlier orders survives.
/// </summary>
public sealed record RecordFormularyDecisionCommand(
    Guid MedicationConceptId,
    FormularyStatus Status,
    DateOnly EffectiveFrom,
    bool RequiresApproval,
    DateOnly? ReviewDate,
    string? DecisionReference,
    string? RationaleNotes,
    IReadOnlyList<FormularyRestrictionInput>? Restrictions) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:formulary:govern";

    public string EntityName => "FormularyEntry";
}

public sealed class RecordFormularyDecisionCommandValidator : AbstractValidator<RecordFormularyDecisionCommand>
{
    public RecordFormularyDecisionCommandValidator()
    {
        RuleFor(x => x.MedicationConceptId).NotEmpty();
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.DecisionReference).MaximumLength(200);
        RuleFor(x => x.RationaleNotes).MaximumLength(4000);
        RuleForEach(x => x.Restrictions).ChildRules(restriction =>
        {
            restriction.RuleFor(r => r.RestrictionType).IsInEnum();
            restriction.RuleFor(r => r.RequiredPrivilegeCode).MaximumLength(64);
            restriction.RuleFor(r => r.Notes).MaximumLength(1000);
            restriction.RuleFor(r => r.MinimumAgeYears).InclusiveBetween(0, 130).When(r => r.MinimumAgeYears is not null);
            restriction.RuleFor(r => r.MaximumAgeYears).InclusiveBetween(0, 130).When(r => r.MaximumAgeYears is not null);
        });
    }
}

public sealed class RecordFormularyDecisionCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<RecordFormularyDecisionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordFormularyDecisionCommand request, CancellationToken cancellationToken)
    {
        var conceptExists = await dbContext.MedicationConcepts.AsNoTracking()
            .AnyAsync(c => c.Id == request.MedicationConceptId, cancellationToken);

        if (!conceptExists)
        {
            return Result.Failure<Guid>(Error.Validation(
                "Formulary.InvalidMedication", "The selected medication does not exist."));
        }

        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        var current = await dbContext.FormularyEntries
            .Where(e => e.MedicationConceptId == request.MedicationConceptId)
            .OrderByDescending(e => e.Version)
            .FirstOrDefaultAsync(cancellationToken);

        FormularyEntry entry;

        try
        {
            if (current is null)
            {
                entry = FormularyEntry.Create(
                    request.MedicationConceptId, request.Status, request.EffectiveFrom, request.RequiresApproval,
                    effectiveTo: null, request.ReviewDate, request.DecisionReference, request.RationaleNotes,
                    currentUser.UserId, today);
            }
            else
            {
                entry = current.SupersedeWith(
                    request.Status, request.EffectiveFrom, request.RequiresApproval, request.ReviewDate,
                    request.DecisionReference, request.RationaleNotes, currentUser.UserId, today);
            }
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Formulary.InvalidRequest", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("Formulary.InvalidSupersession", ex.Message));
        }

        var restrictionResult = await BuildRestrictionsAsync(entry.Id, request.Restrictions, cancellationToken);
        if (restrictionResult.IsFailure)
            return Result.Failure<Guid>(restrictionResult.FirstError);

        entry.ReplaceRestrictions(restrictionResult.Value);

        await unitOfWork.Repository<FormularyEntry>().AddAsync(entry, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(entry.Id);
    }

    private async Task<Result<List<FormularyRestriction>>> BuildRestrictionsAsync(
        Guid entryId, IReadOnlyList<FormularyRestrictionInput>? inputs, CancellationToken cancellationToken)
    {
        var restrictions = new List<FormularyRestriction>();

        foreach (var input in inputs ?? [])
        {
            var referenceError = await ValidateRestrictionReferencesAsync(input, cancellationToken);
            if (referenceError is not null)
                return Result.Failure<List<FormularyRestriction>>(referenceError);

            try
            {
                restrictions.Add(FormularyRestriction.Create(
                    entryId, input.RestrictionType, input.SpecialtyItemId, input.IndicationDiagnosisId,
                    input.PharmacyLocationId, input.RequiredPrivilegeCode, input.PatientTypeItemId,
                    input.MinimumAgeYears, input.MaximumAgeYears, input.Notes));
            }
            catch (ArgumentException ex)
            {
                return Result.Failure<List<FormularyRestriction>>(
                    Error.Validation("Formulary.InvalidRestriction", ex.Message));
            }
        }

        return Result.Success(restrictions);
    }

    private async Task<Error?> ValidateRestrictionReferencesAsync(
        FormularyRestrictionInput input, CancellationToken cancellationToken)
    {
        var catalogIds = new[] { input.SpecialtyItemId, input.PatientTypeItemId }
            .Where(id => id is not null).Select(id => id!.Value).ToList();

        if (catalogIds.Count > 0)
        {
            var found = await dbContext.ClinicalCatalogItems.AsNoTracking()
                .CountAsync(i => catalogIds.Contains(i.Id) && i.IsActive, cancellationToken);

            if (found != catalogIds.Count)
                return Error.Validation("Formulary.InvalidRestrictionReference", "A selected restriction value is not an active reference value.");
        }

        if (input.IndicationDiagnosisId is { } diagnosisId)
        {
            var valid = await dbContext.DiagnosisDefinitions.AsNoTracking()
                .AnyAsync(d => d.Id == diagnosisId && d.IsActive, cancellationToken);

            if (!valid)
                return Error.Validation("Formulary.InvalidIndication", "The selected indication is not an active diagnosis.");
        }

        if (input.PharmacyLocationId is { } locationId)
        {
            var valid = await dbContext.PharmacyLocations.AsNoTracking()
                .AnyAsync(l => l.Id == locationId && l.IsActive, cancellationToken);

            if (!valid)
                return Error.Validation("Formulary.InvalidLocation", "The selected pharmacy location is not active.");
        }

        return null;
    }
}

// ---- Amend descriptive fields ----------------------------------------------------------------

/// <summary>
/// Corrects a decision's descriptive fields (review date, minute reference, rationale). Status and
/// effective dates are deliberately absent -- changing what was decided goes through
/// <see cref="RecordFormularyDecisionCommand"/> so it produces a new version (spec §6, §54).
/// </summary>
public sealed record AmendFormularyEntryCommand(
    Guid Id,
    DateOnly? ReviewDate,
    string? DecisionReference,
    string? RationaleNotes) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:formulary:govern";

    public string EntityName => "FormularyEntry";

    public string? EntityId => Id.ToString();
}

public sealed class AmendFormularyEntryCommandValidator : AbstractValidator<AmendFormularyEntryCommand>
{
    public AmendFormularyEntryCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.DecisionReference).MaximumLength(200);
        RuleFor(x => x.RationaleNotes).MaximumLength(4000);
    }
}

public sealed class AmendFormularyEntryCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<AmendFormularyEntryCommand, Result>
{
    public async Task<Result> Handle(AmendFormularyEntryCommand request, CancellationToken cancellationToken)
    {
        var entry = await dbContext.FormularyEntries.FirstOrDefaultAsync(e => e.Id == request.Id, cancellationToken);

        if (entry is null)
            return Result.Failure(Error.NotFound("Formulary.NotFound", "The requested formulary decision does not exist."));

        entry.AmendDetails(request.ReviewDate, request.DecisionReference, request.RationaleNotes);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
