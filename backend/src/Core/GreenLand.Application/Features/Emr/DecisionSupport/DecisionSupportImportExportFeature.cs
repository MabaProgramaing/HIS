using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.DecisionSupport;

// Import and export of the decision-support knowledge base (spec §61, §62).
//
// The engine ships empty on principle: pharmacology is licensed content the hospital brings, not
// something the software invents. This is the loading dock. Rows reference medications and catalog
// items by their CODES -- the identifiers a pharmacy's spreadsheet actually carries -- and the
// server resolves them. Resolution is all-or-nothing: one bad row rejects the file with row-level
// errors and nothing half-applies, because half a safety knowledge base is worse than none while
// looking better.

// --- Import row shapes (code-referenced, as a hospital file carries them) ----

public sealed record InteractionImportRow(
    string? LeftMedicationCode,
    string? LeftClassCode,
    string? LeftLabel,
    string? RightMedicationCode,
    string? RightClassCode,
    string? RightLabel,
    string Severity,
    string Effect,
    string? Management);

public sealed record CrossReactivityImportRow(
    string AllergenCode,
    string? MedicationCode,
    string? ClassCode,
    string Severity,
    string? Note);

public sealed record DoseRuleImportRow(
    string MedicationCode,
    string DoseUnitCode,
    string? Route,
    int? MinAgeYears,
    int? MaxAgeYears,
    decimal? MinSingleDose,
    decimal? MaxSingleDose,
    decimal? MaxSingleDosePerKg);

public sealed record ImportDecisionSupportRulesCommand(
    string FileName,
    string Source,
    /// <summary>Merge adds alongside active rules; Replace retires every active rule first.</summary>
    string Mode,
    IReadOnlyList<InteractionImportRow> Interactions,
    IReadOnlyList<CrossReactivityImportRow> CrossReactivity,
    IReadOnlyList<DoseRuleImportRow> DoseRules) : ICommand<Result<DecisionSupportImportResultDto>>, IRequirePermission
{
    public string PermissionCode => "emr:decision-support:manage";
}

public sealed record ImportRowError(string Section, int RowNumber, string Error);

public sealed record DecisionSupportImportResultDto(
    Guid? BatchId,
    bool Applied,
    int InteractionCount,
    int CrossReactivityCount,
    int DoseRuleCount,
    IReadOnlyList<ImportRowError> Errors);

public sealed class ImportDecisionSupportRulesCommandValidator : AbstractValidator<ImportDecisionSupportRulesCommand>
{
    public ImportDecisionSupportRulesCommandValidator()
    {
        RuleFor(x => x.Source).NotEmpty().MaximumLength(200)
            .WithMessage("The content source (publisher, formulary year, committee) is required.");
        RuleFor(x => x.Mode).Must(mode => mode is "Merge" or "Replace")
            .WithMessage("Mode must be Merge or Replace.");
        RuleFor(x => x)
            .Must(x => x.Interactions.Count + x.CrossReactivity.Count + x.DoseRules.Count > 0)
            .WithMessage("The file contains no rules.");
    }
}

public sealed class ImportDecisionSupportRulesCommandHandler(
    IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ImportDecisionSupportRulesCommand, Result<DecisionSupportImportResultDto>>
{
    public async Task<Result<DecisionSupportImportResultDto>> Handle(
        ImportDecisionSupportRulesCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<DecisionSupportImportResultDto>(Error.Unauthorized("DecisionSupport.NoUser", "No signed-in user."));

        var errors = new List<ImportRowError>();

        // --- resolve every code up front -------------------------------------

        var medicationCodes = request.Interactions.SelectMany(r => new[] { r.LeftMedicationCode, r.RightMedicationCode })
            .Concat(request.CrossReactivity.Select(r => r.MedicationCode))
            .Concat(request.DoseRules.Select(r => (string?)r.MedicationCode))
            .Where(code => !string.IsNullOrWhiteSpace(code))
            .Select(code => code!.Trim().ToUpperInvariant())
            .Distinct()
            .ToList();

        var medications = await dbContext.MedicationDefinitions.AsNoTracking()
            .Where(d => medicationCodes.Contains(d.Code))
            .Select(d => new { d.Code, d.Id, d.NameEn })
            .ToDictionaryAsync(d => d.Code, d => (d.Id, Name: d.NameEn), cancellationToken);

        var classCodes = request.Interactions.SelectMany(r => new[] { r.LeftClassCode, r.RightClassCode })
            .Concat(request.CrossReactivity.Select(r => r.ClassCode))
            .Where(code => !string.IsNullOrWhiteSpace(code))
            .Select(code => code!.Trim().ToUpperInvariant())
            .Distinct()
            .ToList();

        var classes = await LookupCatalog(dbContext, "therapeutic-class", classCodes, cancellationToken);

        var allergenCodes = request.CrossReactivity
            .Where(r => !string.IsNullOrWhiteSpace(r.AllergenCode))
            .Select(r => r.AllergenCode.Trim().ToUpperInvariant())
            .Distinct()
            .ToList();

        var allergens = await LookupCatalog(dbContext, "allergen", allergenCodes, cancellationToken);

        var doseUnitCodes = request.DoseRules
            .Where(r => !string.IsNullOrWhiteSpace(r.DoseUnitCode))
            .Select(r => r.DoseUnitCode.Trim().ToUpperInvariant())
            .Distinct()
            .ToList();

        var doseUnits = await LookupCatalog(dbContext, "dose-unit", doseUnitCodes, cancellationToken);

        // --- build rules, collecting row errors -------------------------------

        var interactions = new List<DrugInteractionRule>();

        for (var index = 0; index < request.Interactions.Count; index++)
        {
            var row = request.Interactions[index];
            var left = ResolveSide(row.LeftMedicationCode, row.LeftClassCode, row.LeftLabel, medications, classes, "left", index, errors);
            var right = ResolveSide(row.RightMedicationCode, row.RightClassCode, row.RightLabel, medications, classes, "right", index, errors);
            var severity = ParseSeverity(row.Severity, "interactions", index, errors);

            if (left is null || right is null || severity is null)
                continue;

            try
            {
                interactions.Add(DrugInteractionRule.Create(
                    left.Value.Label, right.Value.Label, severity.Value, row.Effect, request.Source,
                    left.Value.MedicationId, left.Value.ClassId, right.Value.MedicationId, right.Value.ClassId,
                    row.Management));
            }
            catch (ArgumentException exception)
            {
                errors.Add(new ImportRowError("interactions", index + 1, exception.Message));
            }
        }

        var crossReactivity = new List<AllergyCrossReactivityRule>();

        for (var index = 0; index < request.CrossReactivity.Count; index++)
        {
            var row = request.CrossReactivity[index];
            var severity = ParseSeverity(row.Severity, "crossReactivity", index, errors);

            if (!allergens.TryGetValue(row.AllergenCode.Trim().ToUpperInvariant(), out var allergen))
            {
                errors.Add(new ImportRowError("crossReactivity", index + 1,
                    $"Allergen code '{row.AllergenCode}' is not in the allergen catalog."));
                continue;
            }

            var target = ResolveSide(row.MedicationCode, row.ClassCode, null, medications, classes, "target", index, errors, "crossReactivity");

            if (target is null || severity is null)
                continue;

            try
            {
                crossReactivity.Add(AllergyCrossReactivityRule.Create(
                    allergen.Id, allergen.Name, target.Value.Label, severity.Value, request.Source,
                    target.Value.MedicationId, target.Value.ClassId, row.Note));
            }
            catch (ArgumentException exception)
            {
                errors.Add(new ImportRowError("crossReactivity", index + 1, exception.Message));
            }
        }

        var doseRules = new List<MedicationDoseRule>();

        for (var index = 0; index < request.DoseRules.Count; index++)
        {
            var row = request.DoseRules[index];

            if (!medications.TryGetValue(row.MedicationCode.Trim().ToUpperInvariant(), out var medication))
            {
                errors.Add(new ImportRowError("doseRules", index + 1,
                    $"Medication code '{row.MedicationCode}' is not in the medication catalog."));
                continue;
            }


            if (!doseUnits.TryGetValue(row.DoseUnitCode.Trim().ToUpperInvariant(), out var doseUnit))
            {
                errors.Add(new ImportRowError("doseRules", index + 1,
                    $"Dose unit code '{row.DoseUnitCode}' is not in the dose-unit catalog."));
                continue;
            }

            MedicationRoute? route = null;

            if (!string.IsNullOrWhiteSpace(row.Route))
            {
                if (Enum.TryParse<MedicationRoute>(row.Route, ignoreCase: true, out var parsed))
                    route = parsed;
                else
                {
                    errors.Add(new ImportRowError("doseRules", index + 1, $"Unknown route '{row.Route}'."));
                    continue;
                }
            }

            try
            {
                doseRules.Add(MedicationDoseRule.Create(
                    medication.Id, medication.Name, doseUnit.Name, request.Source, doseUnit.Id, route,
                    row.MinAgeYears, row.MaxAgeYears, row.MinSingleDose, row.MaxSingleDose, row.MaxSingleDosePerKg));
            }
            catch (ArgumentException exception)
            {
                errors.Add(new ImportRowError("doseRules", index + 1, exception.Message));
            }
        }

        // --- all-or-nothing --------------------------------------------------

        if (errors.Count > 0)
        {
            return Result.Success(new DecisionSupportImportResultDto(
                null, false, 0, 0, 0, errors));
        }

        var now = dateTimeProvider.UtcNow;

        if (request.Mode == "Replace")
        {
            // Retire, never delete: rules that fired must keep explaining the alerts they raised.
            foreach (var rule in await dbContext.DrugInteractionRules.Where(r => r.IsActive).ToListAsync(cancellationToken))
                rule.Deactivate();
            foreach (var rule in await dbContext.AllergyCrossReactivityRules.Where(r => r.IsActive).ToListAsync(cancellationToken))
                rule.Deactivate();
            foreach (var rule in await dbContext.MedicationDoseRules.Where(r => r.IsActive).ToListAsync(cancellationToken))
                rule.Deactivate();
        }

        var batch = DecisionSupportImportBatch.Create(
            request.FileName, request.Source, request.Mode, userId, now,
            interactions.Count, crossReactivity.Count, doseRules.Count);

        dbContext.DecisionSupportImportBatches.Add(batch);

        foreach (var rule in interactions)
        {
            rule.AttachToBatch(batch.Id);
            dbContext.DrugInteractionRules.Add(rule);
        }

        foreach (var rule in crossReactivity)
        {
            rule.AttachToBatch(batch.Id);
            dbContext.AllergyCrossReactivityRules.Add(rule);
        }

        foreach (var rule in doseRules)
        {
            rule.AttachToBatch(batch.Id);
            dbContext.MedicationDoseRules.Add(rule);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(new DecisionSupportImportResultDto(
            batch.Id, true, interactions.Count, crossReactivity.Count, doseRules.Count, []));
    }

    private static (Guid? MedicationId, Guid? ClassId, string Label)? ResolveSide(
        string? medicationCode,
        string? classCode,
        string? fallbackLabel,
        Dictionary<string, (Guid Id, string Name)> medications,
        Dictionary<string, (Guid Id, string Name)> classes,
        string sideName,
        int index,
        List<ImportRowError> errors,
        string section = "interactions")
    {
        if (!string.IsNullOrWhiteSpace(medicationCode))
        {
            if (medications.TryGetValue(medicationCode.Trim().ToUpperInvariant(), out var medication))
                return (medication.Id, null, medication.Name);

            errors.Add(new ImportRowError(section, index + 1,
                $"Medication code '{medicationCode}' ({sideName}) is not in the medication catalog."));
            return null;
        }

        if (!string.IsNullOrWhiteSpace(classCode))
        {
            if (classes.TryGetValue(classCode.Trim().ToUpperInvariant(), out var therapeuticClass))
                return (null, therapeuticClass.Id, therapeuticClass.Name);

            errors.Add(new ImportRowError(section, index + 1,
                $"Therapeutic class code '{classCode}' ({sideName}) is not in the therapeutic-class catalog."));
            return null;
        }

        errors.Add(new ImportRowError(section, index + 1,
            $"The {sideName} side names neither a medication code nor a class code."));
        return null;
    }

    private static ClinicalAlertSeverity? ParseSeverity(string value, string section, int index, List<ImportRowError> errors)
    {
        if (Enum.TryParse<ClinicalAlertSeverity>(value, ignoreCase: true, out var severity))
            return severity;

        errors.Add(new ImportRowError(section, index + 1,
            $"Unknown severity '{value}' (expected Informational, Warning or Critical)."));
        return null;
    }

    private static async Task<Dictionary<string, (Guid Id, string Name)>> LookupCatalog(
        IApplicationDbContext dbContext, string catalogCode, List<string> codes, CancellationToken cancellationToken)
    {
        if (codes.Count == 0)
            return [];

        return await (
            from item in dbContext.ClinicalCatalogItems.AsNoTracking()
            join catalog in dbContext.ClinicalCatalogs.AsNoTracking() on item.CatalogId equals catalog.Id
            where catalog.Code == catalogCode && codes.Contains(item.Code)
            select new { item.Code, item.Id, item.NameEn })
            .ToDictionaryAsync(item => item.Code, item => (item.Id, item.NameEn), cancellationToken);
    }
}

// --- Export ------------------------------------------------------------------

public sealed record InteractionExportRow(
    string? LeftMedicationCode, string? LeftClassCode, string LeftLabel,
    string? RightMedicationCode, string? RightClassCode, string RightLabel,
    string Severity, string Effect, string? Management, string Source, bool IsActive);

public sealed record CrossReactivityExportRow(
    string AllergenCode, string AllergenLabel, string? MedicationCode, string? ClassCode, string MedicationLabel,
    string Severity, string? Note, string Source, bool IsActive);

public sealed record DoseRuleExportRow(
    string MedicationCode, string MedicationLabel, string? Route, int? MinAgeYears, int? MaxAgeYears,
    decimal? MinSingleDose, decimal? MaxSingleDose, decimal? MaxSingleDosePerKg, string DoseUnitCode,
    string DoseUnitLabel, string Source, bool IsActive);

public sealed record DecisionSupportExportDto(
    int SchemaVersion,
    IReadOnlyList<InteractionExportRow> Interactions,
    IReadOnlyList<CrossReactivityExportRow> CrossReactivity,
    IReadOnlyList<DoseRuleExportRow> DoseRules);

public sealed record ExportDecisionSupportRulesQuery(bool IncludeRetired = false)
    : IQuery<Result<DecisionSupportExportDto>>, IRequirePermission
{
    public string PermissionCode => "emr:decision-support:read";
}

public sealed class ExportDecisionSupportRulesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ExportDecisionSupportRulesQuery, Result<DecisionSupportExportDto>>
{
    public async Task<Result<DecisionSupportExportDto>> Handle(
        ExportDecisionSupportRulesQuery request, CancellationToken cancellationToken)
    {
        // Codes are re-derived at export so the file round-trips through import on another system.
        var medicationCodeById = await dbContext.MedicationDefinitions.AsNoTracking()
            .ToDictionaryAsync(d => d.Id, d => d.Code, cancellationToken);
        var itemCodeById = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .ToDictionaryAsync(i => i.Id, i => i.Code, cancellationToken);

        var interactions = (await dbContext.DrugInteractionRules.AsNoTracking()
            .Where(r => request.IncludeRetired || r.IsActive)
            .ToListAsync(cancellationToken))
            .Select(r => new InteractionExportRow(
                Code(medicationCodeById, r.LeftMedicationDefinitionId), Code(itemCodeById, r.LeftTherapeuticClassItemId), r.LeftLabel,
                Code(medicationCodeById, r.RightMedicationDefinitionId), Code(itemCodeById, r.RightTherapeuticClassItemId), r.RightLabel,
                r.Severity.ToString(), r.Effect, r.Management, r.Source, r.IsActive))
            .ToList();

        var crossReactivity = (await dbContext.AllergyCrossReactivityRules.AsNoTracking()
            .Where(r => request.IncludeRetired || r.IsActive)
            .ToListAsync(cancellationToken))
            .Select(r => new CrossReactivityExportRow(
                Code(itemCodeById, r.AllergenItemId) ?? string.Empty, r.AllergenLabel,
                Code(medicationCodeById, r.MedicationDefinitionId), Code(itemCodeById, r.TherapeuticClassItemId), r.MedicationLabel,
                r.Severity.ToString(), r.Note, r.Source, r.IsActive))
            .ToList();

        var doseRules = (await dbContext.MedicationDoseRules.AsNoTracking()
            .Where(r => request.IncludeRetired || r.IsActive)
            .ToListAsync(cancellationToken))
            .Select(r => new DoseRuleExportRow(
                Code(medicationCodeById, r.MedicationDefinitionId) ?? string.Empty, r.MedicationLabel,
                r.Route?.ToString(), r.MinAgeYears, r.MaxAgeYears, r.MinSingleDose, r.MaxSingleDose,
                r.MaxSingleDosePerKg, Code(itemCodeById, r.DoseUnitItemId) ?? string.Empty, r.DoseUnitLabel,
                r.Source, r.IsActive))
            .ToList();

        return Result.Success(new DecisionSupportExportDto(1, interactions, crossReactivity, doseRules));
    }

    private static string? Code(Dictionary<Guid, string> byId, Guid? id) =>
        id is { } key ? byId.GetValueOrDefault(key) : null;
}

// --- Batches -----------------------------------------------------------------

public sealed record ImportBatchDto(
    Guid Id, string FileName, string Source, string Mode, Guid ImportedBy, string? ImportedByName,
    DateTimeOffset ImportedAt, int InteractionCount, int CrossReactivityCount, int DoseRuleCount,
    bool IsRetired, DateTimeOffset? RetiredAt);

public sealed record ListImportBatchesQuery : IQuery<Result<IReadOnlyList<ImportBatchDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:decision-support:read";
}

public sealed class ListImportBatchesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListImportBatchesQuery, Result<IReadOnlyList<ImportBatchDto>>>
{
    public async Task<Result<IReadOnlyList<ImportBatchDto>>> Handle(
        ListImportBatchesQuery request, CancellationToken cancellationToken)
    {
        var batches = await dbContext.DecisionSupportImportBatches.AsNoTracking().ToListAsync(cancellationToken);

        var userIds = batches.Select(b => b.ImportedBy).Distinct().ToList();
        var names = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => $"{u.Name.FirstName} {u.Name.LastName}".Trim(), cancellationToken);

        return Result.Success<IReadOnlyList<ImportBatchDto>>(batches
            .OrderByDescending(b => b.ImportedAt)
            .Select(b => new ImportBatchDto(
                b.Id, b.FileName, b.Source, b.Mode, b.ImportedBy, names.GetValueOrDefault(b.ImportedBy),
                b.ImportedAt, b.InteractionCount, b.CrossReactivityCount, b.DoseRuleCount, b.IsRetired, b.RetiredAt))
            .ToList());
    }
}

/// <summary>Retires a batch and every rule it loaded -- how last year's content is switched off.</summary>
public sealed record RetireImportBatchCommand(Guid BatchId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:decision-support:manage";
}

public sealed class RetireImportBatchCommandHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RetireImportBatchCommand, Result>
{
    public async Task<Result> Handle(RetireImportBatchCommand request, CancellationToken cancellationToken)
    {
        var batch = await dbContext.DecisionSupportImportBatches
            .FirstOrDefaultAsync(b => b.Id == request.BatchId, cancellationToken);

        if (batch is null)
            return Result.Failure(Error.NotFound("DecisionSupport.BatchNotFound", "Import batch not found."));

        try
        {
            batch.Retire(dateTimeProvider.UtcNow);
        }
        catch (InvalidOperationException exception)
        {
            return Result.Failure(Error.Conflict("DecisionSupport.BatchAlreadyRetired", exception.Message));
        }

        foreach (var rule in await dbContext.DrugInteractionRules
            .Where(r => r.ImportBatchId == batch.Id && r.IsActive).ToListAsync(cancellationToken))
            rule.Deactivate();

        foreach (var rule in await dbContext.AllergyCrossReactivityRules
            .Where(r => r.ImportBatchId == batch.Id && r.IsActive).ToListAsync(cancellationToken))
            rule.Deactivate();

        foreach (var rule in await dbContext.MedicationDoseRules
            .Where(r => r.ImportBatchId == batch.Id && r.IsActive).ToListAsync(cancellationToken))
            rule.Deactivate();

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
