using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Compounding;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record FormulaIngredientDto(
    Guid Id,
    Guid MedicationConceptId,
    string MedicationName,
    decimal Quantity,
    Guid? UnitOfMeasureId,
    string? UnitName,
    bool IsBaseSolution,
    int DisplayOrder,
    string? Notes);

public sealed record FormulaVersionDto(
    Guid Id,
    Guid CompoundingFormulaId,
    int Version,
    FormulaVersionStatus Status,
    string Procedure,
    decimal ExpectedYield,
    decimal? YieldTolerancePercent,
    string? Packaging,
    Guid? StorageConditionItemId,
    string? StorageConditionName,
    int? BeyondUseHours,
    string? StabilityReference,
    string? EquipmentNotes,
    Guid? PublishedByUserId,
    string? PublishedByName,
    DateTimeOffset? PublishedAt,
    DateTimeOffset? RetiredAt,
    IReadOnlyList<FormulaIngredientDto> Ingredients);

public sealed record FormulaDto(
    Guid Id,
    string Code,
    string NameEn,
    string? NameAr,
    CompoundingType CompoundingType,
    bool RequiresSterileFacility,
    bool IsHazardous,
    Guid? ProducedMedicationConceptId,
    string? ProducedMedicationName,
    Guid? YieldUnitOfMeasureId,
    string? YieldUnitName,
    bool IsActive,
    int? PublishedVersion,
    IReadOnlyList<FormulaVersionDto> Versions);

// ---- Queries ---------------------------------------------------------------------------------

public sealed record ListFormulasQuery(
    string? Search = null, CompoundingType? CompoundingType = null, bool? IsActive = null, int Limit = 100)
    : IQuery<Result<IReadOnlyList<FormulaDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:compounding:read";
}

public sealed record GetFormulaQuery(Guid Id) : IQuery<Result<FormulaDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:compounding:read";
}

internal static class FormulaReader
{
    internal static async Task<List<FormulaDto>> BuildAsync(
        IApplicationDbContext dbContext, IQueryable<CompoundingFormula> query, CancellationToken cancellationToken)
    {
        var formulas = await query.ToListAsync(cancellationToken);

        if (formulas.Count == 0)
            return [];

        var ids = formulas.Select(f => f.Id).ToList();

        var versions = await dbContext.CompoundingFormulaVersions.AsNoTracking()
            .Where(v => ids.Contains(v.CompoundingFormulaId))
            .ToListAsync(cancellationToken);

        var versionIds = versions.Select(v => v.Id).ToList();

        var ingredients = versionIds.Count == 0
            ? []
            : await dbContext.CompoundingFormulaIngredients.AsNoTracking()
                .Where(i => versionIds.Contains(i.CompoundingFormulaVersionId))
                .Select(i => new
                {
                    Ingredient = i,
                    MedicationName = dbContext.MedicationConcepts.Where(c => c.Id == i.MedicationConceptId)
                        .Select(c => c.GenericNameEn + (c.StrengthDisplay == null ? "" : " " + c.StrengthDisplay))
                        .FirstOrDefault(),
                    UnitName = dbContext.UnitsOfMeasure.Where(u => u.Id == i.UnitOfMeasureId)
                        .Select(u => u.Name).FirstOrDefault(),
                })
                .ToListAsync(cancellationToken);

        var catalogIds = versions.Where(v => v.StorageConditionItemId is not null)
            .Select(v => v.StorageConditionItemId!.Value).Distinct().ToList();
        var catalogNames = catalogIds.Count == 0
            ? []
            : await dbContext.ClinicalCatalogItems.AsNoTracking()
                .Where(i => catalogIds.Contains(i.Id))
                .ToDictionaryAsync(i => i.Id, i => i.NameEn, cancellationToken);

        var publisherIds = versions.Where(v => v.PublishedByUserId is not null)
            .Select(v => v.PublishedByUserId!.Value).Distinct().ToList();
        var publishers = publisherIds.Count == 0
            ? []
            : await dbContext.AppUsers.AsNoTracking()
                .Where(u => publisherIds.Contains(u.Id))
                .Select(u => new { u.Id, u.Name.FirstName, u.Name.LastName })
                .ToDictionaryAsync(u => u.Id, u => $"{u.FirstName} {u.LastName}", cancellationToken);

        var conceptIds = formulas.Where(f => f.ProducedMedicationConceptId is not null)
            .Select(f => f.ProducedMedicationConceptId!.Value).Distinct().ToList();
        var conceptNames = conceptIds.Count == 0
            ? []
            : await dbContext.MedicationConcepts.AsNoTracking()
                .Where(c => conceptIds.Contains(c.Id))
                .ToDictionaryAsync(c => c.Id, c => c.GenericNameEn, cancellationToken);

        var uomIds = formulas.Where(f => f.YieldUnitOfMeasureId is not null)
            .Select(f => f.YieldUnitOfMeasureId!.Value).Distinct().ToList();
        var uomNames = uomIds.Count == 0
            ? []
            : await dbContext.UnitsOfMeasure.AsNoTracking()
                .Where(u => uomIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.Name, cancellationToken);

        return formulas.Select(formula =>
        {
            var formulaVersions = versions
                .Where(v => v.CompoundingFormulaId == formula.Id)
                .OrderByDescending(v => v.Version)
                .Select(v => new FormulaVersionDto(
                    v.Id,
                    v.CompoundingFormulaId,
                    v.Version,
                    v.Status,
                    v.Procedure,
                    v.ExpectedYield,
                    v.YieldTolerancePercent,
                    v.Packaging,
                    v.StorageConditionItemId,
                    v.StorageConditionItemId is { } s ? catalogNames.GetValueOrDefault(s) : null,
                    v.BeyondUseHours,
                    v.StabilityReference,
                    v.EquipmentNotes,
                    v.PublishedByUserId,
                    v.PublishedByUserId is { } p ? publishers.GetValueOrDefault(p) : null,
                    v.PublishedAt,
                    v.RetiredAt,
                    ingredients
                        .Where(i => i.Ingredient.CompoundingFormulaVersionId == v.Id)
                        .OrderBy(i => i.Ingredient.DisplayOrder)
                        .Select(i => new FormulaIngredientDto(
                            i.Ingredient.Id,
                            i.Ingredient.MedicationConceptId,
                            i.MedicationName ?? string.Empty,
                            i.Ingredient.Quantity,
                            i.Ingredient.UnitOfMeasureId,
                            i.UnitName,
                            i.Ingredient.IsBaseSolution,
                            i.Ingredient.DisplayOrder,
                            i.Ingredient.Notes))
                        .ToList()))
                .ToList();

            return new FormulaDto(
                formula.Id,
                formula.Code,
                formula.NameEn,
                formula.NameAr,
                formula.CompoundingType,
                formula.RequiresSterileFacility,
                formula.IsHazardous,
                formula.ProducedMedicationConceptId,
                formula.ProducedMedicationConceptId is { } c ? conceptNames.GetValueOrDefault(c) : null,
                formula.YieldUnitOfMeasureId,
                formula.YieldUnitOfMeasureId is { } u ? uomNames.GetValueOrDefault(u) : null,
                formula.IsActive,
                formulaVersions.FirstOrDefault(v => v.Status == FormulaVersionStatus.Published)?.Version,
                formulaVersions);
        }).ToList();
    }
}

public sealed class ListFormulasQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListFormulasQuery, Result<IReadOnlyList<FormulaDto>>>
{
    public async Task<Result<IReadOnlyList<FormulaDto>>> Handle(
        ListFormulasQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.CompoundingFormulas.AsNoTracking();

        if (request.CompoundingType is { } type)
            query = query.Where(f => f.CompoundingType == type);

        if (request.IsActive is { } isActive)
            query = query.Where(f => f.IsActive == isActive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(f =>
                f.Code.ToLower().Contains(term)
                || f.NameEn.ToLower().Contains(term)
                || (f.NameAr != null && f.NameAr.ToLower().Contains(term)));
        }

        var rows = await FormulaReader.BuildAsync(
            dbContext, query.OrderBy(f => f.NameEn).Take(Math.Clamp(request.Limit, 1, 500)), cancellationToken);

        return Result.Success<IReadOnlyList<FormulaDto>>(rows);
    }
}

public sealed class GetFormulaQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetFormulaQuery, Result<FormulaDto>>
{
    public async Task<Result<FormulaDto>> Handle(GetFormulaQuery request, CancellationToken cancellationToken)
    {
        var rows = await FormulaReader.BuildAsync(
            dbContext, dbContext.CompoundingFormulas.AsNoTracking().Where(f => f.Id == request.Id), cancellationToken);

        return rows.Count == 0
            ? Result.Failure<FormulaDto>(Error.NotFound("CompoundingFormula.NotFound", "The requested formula does not exist."))
            : Result.Success(rows[0]);
    }
}

// ---- Formula authoring -----------------------------------------------------------------------

public sealed record SaveFormulaCommand(
    Guid? Id,
    string Code,
    string NameEn,
    string? NameAr,
    CompoundingType CompoundingType,
    Guid? ProducedMedicationConceptId,
    Guid? YieldUnitOfMeasureId) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:compounding:author";

    public string EntityName => "CompoundingFormula";

    public string? EntityId => Id?.ToString();
}

public sealed class SaveFormulaCommandValidator : AbstractValidator<SaveFormulaCommand>
{
    public SaveFormulaCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(64);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(300);
        RuleFor(x => x.NameAr).MaximumLength(300);
        RuleFor(x => x.CompoundingType).IsInEnum();
    }
}

public sealed class SaveFormulaCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SaveFormulaCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SaveFormulaCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var codeTaken = await dbContext.CompoundingFormulas.AsNoTracking()
            .AnyAsync(f => f.Code == code && (request.Id == null || f.Id != request.Id), cancellationToken);

        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict("CompoundingFormula.DuplicateCode", $"A formula with code '{code}' already exists."));

        if (request.ProducedMedicationConceptId is { } conceptId)
        {
            var conceptValid = await dbContext.MedicationConcepts.AsNoTracking()
                .AnyAsync(c => c.Id == conceptId && c.IsActive, cancellationToken);

            if (!conceptValid)
            {
                return Result.Failure<Guid>(Error.Validation(
                    "CompoundingFormula.InvalidMedication", "The produced medication is not an active catalog entry."));
            }
        }

        try
        {
            if (request.Id is { } id)
            {
                var existing = await dbContext.CompoundingFormulas.FirstOrDefaultAsync(f => f.Id == id, cancellationToken);

                if (existing is null)
                    return Result.Failure<Guid>(Error.NotFound("CompoundingFormula.NotFound", "The requested formula does not exist."));

                existing.Update(
                    request.NameEn, request.NameAr, request.CompoundingType,
                    request.ProducedMedicationConceptId, request.YieldUnitOfMeasureId);

                await unitOfWork.SaveChangesAsync(cancellationToken);

                return Result.Success(existing.Id);
            }

            var formula = CompoundingFormula.Create(
                code, request.NameEn, request.CompoundingType, request.NameAr,
                request.ProducedMedicationConceptId, request.YieldUnitOfMeasureId);

            await unitOfWork.Repository<CompoundingFormula>().AddAsync(formula, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success(formula.Id);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("CompoundingFormula.InvalidRequest", ex.Message));
        }
    }
}

public sealed record FormulaIngredientInput(
    Guid MedicationConceptId,
    decimal Quantity,
    Guid? UnitOfMeasureId = null,
    bool IsBaseSolution = false,
    int DisplayOrder = 0,
    string? Notes = null);

/// <summary>
/// Creates or edits a **draft** formula version (spec §33). A published version is immutable: the
/// only way to change a recipe is a new version, so a preparation made from the old one still
/// explains itself.
/// </summary>
public sealed record SaveFormulaVersionCommand(
    Guid CompoundingFormulaId,
    Guid? VersionId,
    string Procedure,
    decimal ExpectedYield,
    decimal? YieldTolerancePercent,
    string? Packaging,
    Guid? StorageConditionItemId,
    int? BeyondUseHours,
    string? StabilityReference,
    string? EquipmentNotes,
    IReadOnlyList<FormulaIngredientInput> Ingredients) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:compounding:author";

    public string EntityName => "CompoundingFormulaVersion";

    public string? EntityId => VersionId?.ToString();
}

public sealed class SaveFormulaVersionCommandValidator : AbstractValidator<SaveFormulaVersionCommand>
{
    public SaveFormulaVersionCommandValidator()
    {
        RuleFor(x => x.CompoundingFormulaId).NotEmpty();
        RuleFor(x => x.Procedure).NotEmpty().MaximumLength(8000);
        RuleFor(x => x.ExpectedYield).GreaterThan(0);
        RuleFor(x => x.YieldTolerancePercent).InclusiveBetween(0, 100).When(x => x.YieldTolerancePercent is not null);
        RuleFor(x => x.BeyondUseHours).GreaterThan(0).When(x => x.BeyondUseHours is not null);
        RuleFor(x => x.Packaging).MaximumLength(300);
        RuleFor(x => x.StabilityReference).MaximumLength(500);
        RuleFor(x => x.EquipmentNotes).MaximumLength(1000);
        RuleFor(x => x.Ingredients).NotEmpty().WithMessage("A recipe needs at least one ingredient.");
        RuleForEach(x => x.Ingredients).ChildRules(ingredient =>
        {
            ingredient.RuleFor(i => i.MedicationConceptId).NotEmpty();
            ingredient.RuleFor(i => i.Quantity).GreaterThan(0);
            ingredient.RuleFor(i => i.Notes).MaximumLength(1000);
        });
    }
}

public sealed class SaveFormulaVersionCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SaveFormulaVersionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SaveFormulaVersionCommand request, CancellationToken cancellationToken)
    {
        var formula = await dbContext.CompoundingFormulas.AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == request.CompoundingFormulaId, cancellationToken);

        if (formula is null)
            return Result.Failure<Guid>(Error.Validation("CompoundingFormula.NotFound", "The specified formula does not exist."));

        // An admixture has exactly one vehicle; two bases is a recipe nobody can follow (spec §34).
        if (request.Ingredients.Count(i => i.IsBaseSolution) > 1)
        {
            return Result.Failure<Guid>(Error.Validation(
                "CompoundingFormulaVersion.MultipleBaseSolutions", "A formula version can have at most one base solution."));
        }

        var conceptIds = request.Ingredients.Select(i => i.MedicationConceptId).Distinct().ToList();
        var activeConcepts = await dbContext.MedicationConcepts.AsNoTracking()
            .CountAsync(c => conceptIds.Contains(c.Id) && c.IsActive, cancellationToken);

        if (activeConcepts != conceptIds.Count)
        {
            return Result.Failure<Guid>(Error.Validation(
                "CompoundingFormulaVersion.InvalidIngredient", "One or more ingredients are not active catalog medications."));
        }

        CompoundingFormulaVersion version;

        try
        {
            if (request.VersionId is { } versionId)
            {
                var existing = await dbContext.CompoundingFormulaVersions
                    .FirstOrDefaultAsync(v => v.Id == versionId, cancellationToken);

                if (existing is null)
                    return Result.Failure<Guid>(Error.NotFound("CompoundingFormulaVersion.NotFound", "The requested version does not exist."));

                existing.UpdateDraft(
                    request.Procedure, request.ExpectedYield, request.YieldTolerancePercent, request.Packaging,
                    request.StorageConditionItemId, request.BeyondUseHours, request.StabilityReference,
                    request.EquipmentNotes);

                version = existing;
            }
            else
            {
                var nextVersion = await dbContext.CompoundingFormulaVersions.AsNoTracking()
                    .Where(v => v.CompoundingFormulaId == request.CompoundingFormulaId)
                    .Select(v => (int?)v.Version)
                    .MaxAsync(cancellationToken) ?? 0;

                version = CompoundingFormulaVersion.CreateDraft(
                    request.CompoundingFormulaId, nextVersion + 1, request.Procedure, request.ExpectedYield,
                    request.YieldTolerancePercent, request.Packaging, request.StorageConditionItemId,
                    request.BeyondUseHours, request.StabilityReference, request.EquipmentNotes);

                await unitOfWork.Repository<CompoundingFormulaVersion>().AddAsync(version, cancellationToken);
            }
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("CompoundingFormulaVersion.Immutable", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("CompoundingFormulaVersion.InvalidRequest", ex.Message));
        }

        // Ingredients are rewritten delete-then-insert with a save between, matching the medication
        // concept's children: soft delete turns a removal into an update, so old and new rows would
        // otherwise collide inside one batch.
        var existingIngredients = await dbContext.CompoundingFormulaIngredients
            .Where(i => i.CompoundingFormulaVersionId == version.Id)
            .ToListAsync(cancellationToken);

        dbContext.CompoundingFormulaIngredients.RemoveRange(existingIngredients);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        foreach (var input in request.Ingredients)
        {
            dbContext.CompoundingFormulaIngredients.Add(CompoundingFormulaIngredient.Create(
                version.Id, input.MedicationConceptId, input.Quantity, input.UnitOfMeasureId,
                input.IsBaseSolution, input.DisplayOrder, input.Notes));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(version.Id);
    }
}

public sealed record PublishFormulaVersionCommand(Guid VersionId)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:compounding:publish";

    public string EntityName => "CompoundingFormulaVersion";

    public string? EntityId => VersionId.ToString();
}

public sealed record RetireFormulaVersionCommand(Guid VersionId)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:compounding:publish";

    public string EntityName => "CompoundingFormulaVersion";

    public string? EntityId => VersionId.ToString();
}

public sealed class FormulaVersionLifecycleHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<PublishFormulaVersionCommand, Result>,
        IRequestHandler<RetireFormulaVersionCommand, Result>
{
    public async Task<Result> Handle(PublishFormulaVersionCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var version = await dbContext.CompoundingFormulaVersions
            .FirstOrDefaultAsync(v => v.Id == request.VersionId, cancellationToken);

        if (version is null)
            return Result.Failure(Error.NotFound("CompoundingFormulaVersion.NotFound", "The requested version does not exist."));

        var hasIngredients = await dbContext.CompoundingFormulaIngredients.AsNoTracking()
            .AnyAsync(i => i.CompoundingFormulaVersionId == version.Id, cancellationToken);

        // Publishing a new version retires the one it replaces: two producible recipes for the same
        // formula would leave "which one do I follow" to chance (spec §33).
        var current = await dbContext.CompoundingFormulaVersions
            .Where(v => v.CompoundingFormulaId == version.CompoundingFormulaId
                        && v.Status == FormulaVersionStatus.Published
                        && v.Id != version.Id)
            .ToListAsync(cancellationToken);

        try
        {
            version.Publish(userId, clock.UtcNow, hasIngredients);

            foreach (var superseded in current)
                superseded.Retire(clock.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("CompoundingFormulaVersion.CannotPublish", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    public async Task<Result> Handle(RetireFormulaVersionCommand request, CancellationToken cancellationToken)
    {
        var version = await dbContext.CompoundingFormulaVersions
            .FirstOrDefaultAsync(v => v.Id == request.VersionId, cancellationToken);

        if (version is null)
            return Result.Failure(Error.NotFound("CompoundingFormulaVersion.NotFound", "The requested version does not exist."));

        try
        {
            version.Retire(clock.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("CompoundingFormulaVersion.CannotRetire", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
