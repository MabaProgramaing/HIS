using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.MedicationCatalog;

// ---- DTOs ------------------------------------------------------------------------------------

/// <summary>Compact row for the medication autocomplete (spec §7, §52.1) -- enough to pick safely, no more.</summary>
public sealed record MedicationConceptLookupDto(
    Guid Id,
    string Code,
    string GenericNameEn,
    string? GenericNameAr,
    string? StrengthDisplay,
    string DoseForm,
    bool IsControlled,
    bool IsHighAlert,
    bool IsHazardous,
    Guid? LasaGroupItemId,
    FormularyStatus? FormularyStatus,
    bool RequiresFormularyApproval);

public sealed record MedicationConceptIngredientDto(
    Guid IngredientItemId,
    string IngredientName,
    decimal? StrengthValue,
    Guid? StrengthUnitItemId,
    string? StrengthUnitName,
    bool IsActiveIngredient);

public sealed record MedicationSynonymDto(string Term, string? LanguageCode, bool IsPreferred);

public sealed record MedicationConceptDto(
    Guid Id,
    string Code,
    string GenericNameEn,
    string? GenericNameAr,
    string? StrengthDisplay,
    Guid DoseFormItemId,
    string DoseFormName,
    Guid DefaultRouteItemId,
    string DefaultRouteName,
    Guid? TherapeuticClassItemId,
    string? TherapeuticClassName,
    Guid? TherapeuticSubclassItemId,
    Guid? DefaultDoseUnitItemId,
    string? DefaultDoseUnitName,
    Guid? DispensingUnitOfMeasureId,
    string? DispensingUnitName,
    bool IsControlled,
    Guid? ControlledCategoryItemId,
    string? ControlledCategoryName,
    bool IsHighAlert,
    Guid? LasaGroupItemId,
    string? LasaGroupName,
    AntimicrobialRestrictionLevel AntimicrobialLevel,
    bool IsHazardous,
    bool RequiresRefrigeration,
    Guid? StorageConditionItemId,
    string? StorageConditionName,
    bool IsPediatricApplicable,
    bool IsNeonatalApplicable,
    Guid? PregnancyCategoryItemId,
    string? PregnancyCategoryName,
    bool RequiresRenalAdjustment,
    bool RequiresHepaticAdjustment,
    string? DosingNotes,
    Guid? MedicationDefinitionId,
    string? StandardCode,
    string? CodingSystem,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    bool IsActive,
    LotSelectionRule LotSelectionRule,
    // HIS-080's storage rules, readable since HIS-201. A rule that cannot be read back is a rule
    // nobody can check, and until HIS-201 nothing could set these either.
    bool RequiresLightProtection,
    bool RequiresControlledAmbient,
    int? MaxTransitMinutes,
    IReadOnlyList<MedicationConceptIngredientDto> Ingredients,
    IReadOnlyList<Guid> RouteItemIds,
    IReadOnlyList<MedicationSynonymDto> Synonyms,
    int ProductCount);

// ---- Search ----------------------------------------------------------------------------------

/// <summary>
/// Server-side medication autocomplete over code, both generic names, brand names, synonyms and the
/// therapeutic class (spec §5, §7, §52.1; HIS-071) -- the one picker every pharmacy screen uses.
/// Never materializes the catalog client-side, ranks an exact code and a name that starts with the
/// term above a mere substring, and by default excludes concepts that are inactive or outside their
/// effective window. The substring matches are served by pg_trgm GIN indexes on lower(name).
/// </summary>
public sealed record SearchMedicationConceptsQuery(
    string? Search,
    bool IncludeInactive = false,
    bool? IsControlled = null,
    Guid? TherapeuticClassItemId = null,
    int Limit = 20) : IQuery<Result<IReadOnlyList<MedicationConceptLookupDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:medications:read";
}

public sealed class SearchMedicationConceptsQueryValidator : AbstractValidator<SearchMedicationConceptsQuery>
{
    public SearchMedicationConceptsQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Limit).InclusiveBetween(1, 100);
    }
}

public sealed class SearchMedicationConceptsQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<SearchMedicationConceptsQuery, Result<IReadOnlyList<MedicationConceptLookupDto>>>
{
    public async Task<Result<IReadOnlyList<MedicationConceptLookupDto>>> Handle(
        SearchMedicationConceptsQuery request, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        var query = dbContext.MedicationConcepts.AsNoTracking();

        if (!request.IncludeInactive)
        {
            query = query.Where(c => c.IsActive
                && (c.EffectiveFrom == null || c.EffectiveFrom <= today)
                && (c.EffectiveTo == null || c.EffectiveTo >= today));
        }

        if (request.IsControlled is { } isControlled)
            query = query.Where(c => c.IsControlled == isControlled);

        if (request.TherapeuticClassItemId is { } classId)
            query = query.Where(c => c.TherapeuticClassItemId == classId);

        var term = string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim().ToLowerInvariant();

        if (term is not null)
        {
            query = query.Where(c =>
                c.Code.ToLower().Contains(term)
                || c.GenericNameEn.ToLower().Contains(term)
                || (c.GenericNameAr != null && c.GenericNameAr.ToLower().Contains(term))
                || dbContext.MedicationSynonyms.Any(s => s.MedicationConceptId == c.Id && s.Term.ToLower().Contains(term))
                || dbContext.MedicationProducts.Any(p => p.MedicationConceptId == c.Id && p.IsActive
                    && (p.BrandNameEn.ToLower().Contains(term) || (p.BrandNameAr != null && p.BrandNameAr.ToLower().Contains(term))))
                || dbContext.ClinicalCatalogItems.Any(i => i.Id == c.TherapeuticClassItemId
                    && (i.NameEn.ToLower().Contains(term) || (i.NameAr != null && i.NameAr.ToLower().Contains(term)))));
        }

        // Exact code, then a name that begins with the term, then everything else: the pharmacist who
        // typed "amox" wants amoxicillin before co-amoxiclav, and a code is always meant literally.
        var ordered = term is null
            ? query.OrderBy(c => c.GenericNameEn)
            : query
                .OrderBy(c => c.Code.ToLower() == term ? 0
                    : c.GenericNameEn.ToLower().StartsWith(term) || (c.GenericNameAr != null && c.GenericNameAr.StartsWith(term)) ? 1
                    : 2)
                .ThenBy(c => c.GenericNameEn);

        var rows = await ordered
            .Take(request.Limit)
            .Select(c => new
            {
                c.Id,
                c.Code,
                c.GenericNameEn,
                c.GenericNameAr,
                c.StrengthDisplay,
                DoseForm = dbContext.ClinicalCatalogItems.Where(i => i.Id == c.DoseFormItemId).Select(i => i.NameEn).FirstOrDefault(),
                c.IsControlled,
                c.IsHighAlert,
                c.IsHazardous,
                c.LasaGroupItemId,
                // The formulary decision in force today, not the newest row: an entry that takes
                // effect next month must not colour today's selection (spec §6).
                Formulary = dbContext.FormularyEntries
                    .Where(f => f.MedicationConceptId == c.Id && f.EffectiveFrom <= today
                                && (f.EffectiveTo == null || f.EffectiveTo >= today))
                    .OrderByDescending(f => f.Version)
                    .Select(f => new { f.Status, f.RequiresApproval })
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(r => new MedicationConceptLookupDto(
                r.Id, r.Code, r.GenericNameEn, r.GenericNameAr, r.StrengthDisplay,
                r.DoseForm ?? string.Empty, r.IsControlled, r.IsHighAlert, r.IsHazardous, r.LasaGroupItemId,
                r.Formulary?.Status, r.Formulary?.RequiresApproval ?? false))
            .ToList();

        return Result.Success<IReadOnlyList<MedicationConceptLookupDto>>(items);
    }
}

// ---- Detail ----------------------------------------------------------------------------------

public sealed record GetMedicationConceptQuery(Guid Id)
    : IQuery<Result<MedicationConceptDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:medications:read";
}

public sealed class GetMedicationConceptQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetMedicationConceptQuery, Result<MedicationConceptDto>>
{
    public async Task<Result<MedicationConceptDto>> Handle(
        GetMedicationConceptQuery request, CancellationToken cancellationToken)
    {
        var concept = await dbContext.MedicationConcepts.AsNoTracking()
            .Include(c => c.Ingredients)
            .Include(c => c.Routes)
            .Include(c => c.Synonyms)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (concept is null)
        {
            return Result.Failure<MedicationConceptDto>(Error.NotFound(
                "MedicationConcept.NotFound", "The requested medication does not exist."));
        }

        var catalogIds = new List<Guid?>
        {
            concept.DoseFormItemId, concept.DefaultRouteItemId, concept.TherapeuticClassItemId,
            concept.DefaultDoseUnitItemId, concept.ControlledCategoryItemId, concept.LasaGroupItemId,
            concept.StorageConditionItemId, concept.PregnancyCategoryItemId,
        };
        catalogIds.AddRange(concept.Ingredients.Select(i => (Guid?)i.IngredientItemId));
        catalogIds.AddRange(concept.Ingredients.Select(i => i.StrengthUnitItemId));

        var wanted = catalogIds.Where(id => id is not null).Select(id => id!.Value).Distinct().ToList();

        var names = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .Where(i => wanted.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.NameEn, cancellationToken);

        var dispensingUnitName = concept.DispensingUnitOfMeasureId is { } uomId
            ? await dbContext.UnitsOfMeasure.AsNoTracking()
                .Where(u => u.Id == uomId).Select(u => u.Name).FirstOrDefaultAsync(cancellationToken)
            : null;

        var productCount = await dbContext.MedicationProducts.AsNoTracking()
            .CountAsync(p => p.MedicationConceptId == concept.Id && p.IsActive, cancellationToken);

        string? NameOf(Guid? id) => id is { } value && names.TryGetValue(value, out var name) ? name : null;

        var dto = new MedicationConceptDto(
            concept.Id,
            concept.Code,
            concept.GenericNameEn,
            concept.GenericNameAr,
            concept.StrengthDisplay,
            concept.DoseFormItemId,
            NameOf(concept.DoseFormItemId) ?? string.Empty,
            concept.DefaultRouteItemId,
            NameOf(concept.DefaultRouteItemId) ?? string.Empty,
            concept.TherapeuticClassItemId,
            NameOf(concept.TherapeuticClassItemId),
            concept.TherapeuticSubclassItemId,
            concept.DefaultDoseUnitItemId,
            NameOf(concept.DefaultDoseUnitItemId),
            concept.DispensingUnitOfMeasureId,
            dispensingUnitName,
            concept.IsControlled,
            concept.ControlledCategoryItemId,
            NameOf(concept.ControlledCategoryItemId),
            concept.IsHighAlert,
            concept.LasaGroupItemId,
            NameOf(concept.LasaGroupItemId),
            concept.AntimicrobialLevel,
            concept.IsHazardous,
            concept.RequiresRefrigeration,
            concept.StorageConditionItemId,
            NameOf(concept.StorageConditionItemId),
            concept.IsPediatricApplicable,
            concept.IsNeonatalApplicable,
            concept.PregnancyCategoryItemId,
            NameOf(concept.PregnancyCategoryItemId),
            concept.RequiresRenalAdjustment,
            concept.RequiresHepaticAdjustment,
            concept.DosingNotes,
            concept.MedicationDefinitionId,
            concept.StandardCode,
            concept.CodingSystem,
            concept.EffectiveFrom,
            concept.EffectiveTo,
            concept.IsActive,
            concept.LotSelectionRule,
            concept.RequiresLightProtection,
            concept.RequiresControlledAmbient,
            concept.MaxTransitMinutes,
            concept.Ingredients
                .Select(i => new MedicationConceptIngredientDto(
                    i.IngredientItemId, NameOf(i.IngredientItemId) ?? string.Empty,
                    i.StrengthValue, i.StrengthUnitItemId, NameOf(i.StrengthUnitItemId), i.IsActiveIngredient))
                .ToList(),
            concept.Routes.Select(r => r.RouteItemId).ToList(),
            concept.Synonyms
                .Select(s => new MedicationSynonymDto(s.Term, s.LanguageCode, s.IsPreferred))
                .ToList(),
            productCount);

        return Result.Success(dto);
    }
}

// ---- Create / update -------------------------------------------------------------------------

public sealed record MedicationIngredientInput(
    Guid IngredientItemId,
    decimal? StrengthValue,
    Guid? StrengthUnitItemId,
    bool IsActiveIngredient = true);

public sealed record MedicationSynonymInput(string Term, string? LanguageCode, bool IsPreferred = false);

public sealed record SaveMedicationConceptCommand(
    Guid? Id,
    string Code,
    string GenericNameEn,
    string? GenericNameAr,
    string? StrengthDisplay,
    Guid DoseFormItemId,
    Guid DefaultRouteItemId,
    Guid? TherapeuticClassItemId,
    Guid? TherapeuticSubclassItemId,
    Guid? DefaultDoseUnitItemId,
    Guid? DispensingUnitOfMeasureId,
    bool IsControlled,
    Guid? ControlledCategoryItemId,
    bool IsHighAlert,
    Guid? LasaGroupItemId,
    AntimicrobialRestrictionLevel AntimicrobialLevel,
    bool IsHazardous,
    bool RequiresRefrigeration,
    Guid? StorageConditionItemId,
    bool IsPediatricApplicable,
    bool IsNeonatalApplicable,
    Guid? PregnancyCategoryItemId,
    bool RequiresRenalAdjustment,
    bool RequiresHepaticAdjustment,
    string? DosingNotes,
    Guid? MedicationDefinitionId,
    string? StandardCode,
    string? CodingSystem,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    IReadOnlyList<MedicationIngredientInput>? Ingredients,
    IReadOnlyList<Guid>? RouteItemIds,
    IReadOnlyList<MedicationSynonymInput>? Synonyms,
    LotSelectionRule? LotSelectionRule = null,
    // HIS-201. MedicationConcept.SetStorageRules had exactly one caller and it was in tests/, so these
    // three were false, false and null on every concept that has ever existed. The consequence was not
    // cosmetic: ColdChainHandoff.ExceedsTransitAllowance is
    // "MaxTransitMinutes is { } max && MinutesOutOfStorage > max", which is false when the allowance is
    // always null -- so a screen reported "within allowance" for a vaccine that had sat out for hours.
    //
    // Nullable, and null means LEAVE AS IS, exactly as LotSelectionRule above does. A plain bool
    // defaulting to false would let any caller that does not yet know about these fields silently clear
    // a rule somebody had set -- and this is a full-save command that every form posts in its entirety.
    bool? RequiresLightProtection = null,
    bool? RequiresControlledAmbient = null,
    int? MaxTransitMinutes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:medications:write";

    public string EntityName => "MedicationConcept";

    public string? EntityId => Id?.ToString();
}

public sealed class SaveMedicationConceptCommandValidator : AbstractValidator<SaveMedicationConceptCommand>
{
    public SaveMedicationConceptCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(64);
        RuleFor(x => x.GenericNameEn).NotEmpty().MaximumLength(300);
        RuleFor(x => x.GenericNameAr).MaximumLength(300);
        RuleFor(x => x.StrengthDisplay).MaximumLength(120);
        RuleFor(x => x.DoseFormItemId).NotEmpty();
        RuleFor(x => x.DefaultRouteItemId).NotEmpty();
        RuleFor(x => x.AntimicrobialLevel).IsInEnum();
        RuleFor(x => x.DosingNotes).MaximumLength(4000);
        RuleFor(x => x.StandardCode).MaximumLength(64);
        RuleFor(x => x.CodingSystem).MaximumLength(64);
        RuleFor(x => x.ControlledCategoryItemId).NotNull().When(x => x.IsControlled)
            .WithMessage("A controlled medication requires a controlled category.");
        // The same bound the domain setter enforces, so a bad value is a validation failure rather than
        // an exception mapped to one.
        RuleFor(x => x.MaxTransitMinutes).InclusiveBetween(1, 1440).When(x => x.MaxTransitMinutes is not null)
            .WithMessage("The transit allowance is between 1 and 1440 minutes.");
        RuleForEach(x => x.Ingredients).ChildRules(ingredient =>
        {
            ingredient.RuleFor(i => i.IngredientItemId).NotEmpty();
            ingredient.RuleFor(i => i.StrengthValue).GreaterThan(0).When(i => i.StrengthValue is not null);
            ingredient.RuleFor(i => i.StrengthUnitItemId).NotNull().When(i => i.StrengthValue is not null);
        });
        RuleForEach(x => x.Synonyms).ChildRules(synonym =>
        {
            synonym.RuleFor(s => s.Term).NotEmpty().MaximumLength(300);
            synonym.RuleFor(s => s.LanguageCode).MaximumLength(8);
        });
    }
}

public sealed class SaveMedicationConceptCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SaveMedicationConceptCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SaveMedicationConceptCommand request, CancellationToken cancellationToken)
    {
        var referenceCheck = await ValidateReferencesAsync(request, cancellationToken);
        if (referenceCheck is not null)
            return Result.Failure<Guid>(referenceCheck);

        var code = request.Code.Trim().ToUpperInvariant();
        var codeTaken = await dbContext.MedicationConcepts.AsNoTracking()
            .AnyAsync(c => c.Code == code && (request.Id == null || c.Id != request.Id), cancellationToken);

        if (codeTaken)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "MedicationConcept.DuplicateCode", $"A medication with code '{code}' already exists."));
        }

        try
        {
            MedicationConcept concept;

            if (request.Id is { } id)
            {
                var existing = await dbContext.MedicationConcepts
                    .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

                if (existing is null)
                {
                    return Result.Failure<Guid>(Error.NotFound(
                        "MedicationConcept.NotFound", "The requested medication does not exist."));
                }

                existing.Update(
                    request.GenericNameEn, request.GenericNameAr, request.DoseFormItemId, request.DefaultRouteItemId,
                    request.StrengthDisplay, request.TherapeuticClassItemId, request.TherapeuticSubclassItemId,
                    request.DefaultDoseUnitItemId, request.DispensingUnitOfMeasureId, request.IsControlled,
                    request.ControlledCategoryItemId, request.IsHighAlert, request.LasaGroupItemId,
                    request.AntimicrobialLevel, request.IsHazardous, request.RequiresRefrigeration,
                    request.StorageConditionItemId, request.IsPediatricApplicable, request.IsNeonatalApplicable,
                    request.PregnancyCategoryItemId, request.RequiresRenalAdjustment, request.RequiresHepaticAdjustment,
                    request.DosingNotes, request.MedicationDefinitionId, request.StandardCode, request.CodingSystem,
                    request.EffectiveFrom, request.EffectiveTo);

                concept = existing;
            }
            else
            {
                concept = MedicationConcept.Create(
                    code, request.GenericNameEn, request.DoseFormItemId, request.DefaultRouteItemId,
                    request.GenericNameAr, request.StrengthDisplay, request.TherapeuticClassItemId,
                    request.TherapeuticSubclassItemId, request.DefaultDoseUnitItemId, request.DispensingUnitOfMeasureId,
                    request.IsControlled, request.ControlledCategoryItemId, request.IsHighAlert, request.LasaGroupItemId,
                    request.AntimicrobialLevel, request.IsHazardous, request.RequiresRefrigeration,
                    request.StorageConditionItemId, request.IsPediatricApplicable, request.IsNeonatalApplicable,
                    request.PregnancyCategoryItemId, request.RequiresRenalAdjustment, request.RequiresHepaticAdjustment,
                    request.DosingNotes, request.MedicationDefinitionId, request.StandardCode, request.CodingSystem,
                    request.EffectiveFrom, request.EffectiveTo);

                await unitOfWork.Repository<MedicationConcept>().AddAsync(concept, cancellationToken);
            }

            // Spec §10: FEFO unless a medication-specific rule says otherwise; a null leaves it as is.
            if (request.LotSelectionRule is { } rule)
                concept.SetLotSelectionRule(rule);

            // HIS-080's storage rules (HIS-201), called the way the line above is. The setter takes all
            // three together, so each field that was not supplied is carried through from the concept
            // rather than defaulted -- otherwise saving a concept to change its name would clear a
            // transit allowance nobody meant to touch.
            if (request.RequiresLightProtection is not null
                || request.RequiresControlledAmbient is not null
                || request.MaxTransitMinutes is not null)
            {
                concept.SetStorageRules(
                    request.RequiresLightProtection ?? concept.RequiresLightProtection,
                    request.RequiresControlledAmbient ?? concept.RequiresControlledAmbient,
                    request.MaxTransitMinutes ?? concept.MaxTransitMinutes);
            }

            await ReplaceChildrenAsync(concept.Id, request, cancellationToken);

            return Result.Success(concept.Id);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("MedicationConcept.InvalidRequest", ex.Message));
        }
    }

    /// <summary>
    /// Rewrites the ingredient, route and synonym rows for a concept. Delete-then-insert with a save
    /// in between rather than clearing the navigation collections: soft delete turns a removal into
    /// an update, so the old and new rows would otherwise collide on the filtered unique indexes
    /// inside one batch. Runs in the command's ambient transaction, so the two saves commit together.
    /// </summary>
    private async Task ReplaceChildrenAsync(
        Guid conceptId, SaveMedicationConceptCommand request, CancellationToken cancellationToken)
    {
        var existingIngredients = await dbContext.MedicationConceptIngredients
            .Where(i => i.MedicationConceptId == conceptId).ToListAsync(cancellationToken);
        var existingRoutes = await dbContext.MedicationConceptRoutes
            .Where(r => r.MedicationConceptId == conceptId).ToListAsync(cancellationToken);
        var existingSynonyms = await dbContext.MedicationSynonyms
            .Where(s => s.MedicationConceptId == conceptId).ToListAsync(cancellationToken);

        dbContext.MedicationConceptIngredients.RemoveRange(existingIngredients);
        dbContext.MedicationConceptRoutes.RemoveRange(existingRoutes);
        dbContext.MedicationSynonyms.RemoveRange(existingSynonyms);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        foreach (var ingredient in request.Ingredients ?? [])
        {
            dbContext.MedicationConceptIngredients.Add(MedicationConceptIngredient.Create(
                conceptId, ingredient.IngredientItemId, ingredient.StrengthValue,
                ingredient.StrengthUnitItemId, ingredient.IsActiveIngredient));
        }

        // The default route is always permitted, so a caller never has to list it twice.
        foreach (var routeItemId in (request.RouteItemIds ?? []).Append(request.DefaultRouteItemId).Distinct())
            dbContext.MedicationConceptRoutes.Add(MedicationConceptRoute.Create(conceptId, routeItemId));

        foreach (var synonym in request.Synonyms ?? [])
            dbContext.MedicationSynonyms.Add(MedicationSynonym.Create(conceptId, synonym.Term, synonym.LanguageCode, synonym.IsPreferred));

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Every catalog reference is checked against an <em>active</em> row: a deactivated value stays
    /// resolvable for historical records but must not be selectable on a new definition (spec §7).
    /// </summary>
    private async Task<Error?> ValidateReferencesAsync(SaveMedicationConceptCommand request, CancellationToken cancellationToken)
    {
        var required = new List<Guid> { request.DoseFormItemId, request.DefaultRouteItemId };
        var optional = new List<Guid?>
        {
            request.TherapeuticClassItemId, request.TherapeuticSubclassItemId, request.DefaultDoseUnitItemId,
            request.ControlledCategoryItemId, request.LasaGroupItemId, request.StorageConditionItemId,
            request.PregnancyCategoryItemId,
        };
        optional.AddRange((request.Ingredients ?? []).Select(i => (Guid?)i.IngredientItemId));
        optional.AddRange((request.Ingredients ?? []).Select(i => i.StrengthUnitItemId));
        optional.AddRange((request.RouteItemIds ?? []).Select(id => (Guid?)id));

        var wanted = required
            .Concat(optional.Where(id => id is not null).Select(id => id!.Value))
            .Distinct()
            .ToList();

        var found = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .Where(i => wanted.Contains(i.Id) && i.IsActive)
            .Select(i => i.Id)
            .ToListAsync(cancellationToken);

        if (found.Count != wanted.Count)
        {
            return Error.Validation(
                "MedicationConcept.InvalidReference",
                "One or more selected reference values do not exist or are no longer active.");
        }

        if (request.DispensingUnitOfMeasureId is { } uomId)
        {
            var uomValid = await dbContext.UnitsOfMeasure.AsNoTracking()
                .AnyAsync(u => u.Id == uomId && u.IsActive, cancellationToken);

            if (!uomValid)
                return Error.Validation("MedicationConcept.InvalidUnit", "The selected dispensing unit is not an active unit of measure.");
        }

        if (request.MedicationDefinitionId is { } definitionId)
        {
            var definitionValid = await dbContext.MedicationDefinitions.AsNoTracking()
                .AnyAsync(m => m.Id == definitionId, cancellationToken);

            if (!definitionValid)
            {
                return Error.Validation(
                    "MedicationConcept.InvalidPrescribingLink",
                    "The selected prescribing-catalog entry does not exist.");
            }

            var linkTaken = await dbContext.MedicationConcepts.AsNoTracking()
                .AnyAsync(
                    c => c.MedicationDefinitionId == definitionId && (request.Id == null || c.Id != request.Id),
                    cancellationToken);

            // One prescribing entry must map to exactly one pharmacy concept, otherwise an incoming
            // EMR order would be ambiguous at intake (spec §15).
            if (linkTaken)
            {
                return Error.Conflict(
                    "MedicationConcept.PrescribingLinkTaken",
                    "That prescribing-catalog entry is already linked to another medication concept.");
            }
        }

        return null;
    }
}

// ---- Activation ------------------------------------------------------------------------------

public sealed record SetMedicationConceptActiveCommand(Guid Id, bool IsActive)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:medications:write";

    public string EntityName => "MedicationConcept";

    public string? EntityId => Id.ToString();
}

public sealed class SetMedicationConceptActiveCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SetMedicationConceptActiveCommand, Result>
{
    public async Task<Result> Handle(SetMedicationConceptActiveCommand request, CancellationToken cancellationToken)
    {
        var concept = await dbContext.MedicationConcepts.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (concept is null)
            return Result.Failure(Error.NotFound("MedicationConcept.NotFound", "The requested medication does not exist."));

        if (request.IsActive)
        {
            concept.Activate();
        }
        else
        {
            // Deactivating a concept whose products are still dispensable would leave the product
            // list offering something the catalog says is withdrawn, so the products go first.
            var activeProducts = await dbContext.MedicationProducts.AsNoTracking()
                .CountAsync(p => p.MedicationConceptId == concept.Id && p.IsActive, cancellationToken);

            if (activeProducts > 0)
            {
                return Result.Failure(Error.Conflict(
                    "MedicationConcept.HasActiveProducts",
                    $"Deactivate this medication's {activeProducts} active product(s) first."));
            }

            concept.Deactivate();
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
