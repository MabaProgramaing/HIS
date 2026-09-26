using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.DecisionSupport;

// Administration of the decision-support knowledge base (spec §61, §62). Authoring these rules is
// a pharmacy responsibility, not a clinical one, so it carries its own manage permission.

public sealed record DrugInteractionRuleDto(
    Guid Id,
    Guid? LeftMedicationDefinitionId,
    Guid? LeftTherapeuticClassItemId,
    string LeftLabel,
    Guid? RightMedicationDefinitionId,
    Guid? RightTherapeuticClassItemId,
    string RightLabel,
    string Severity,
    string Effect,
    string? Management,
    string Source,
    bool IsActive);

public sealed record AllergyCrossReactivityRuleDto(
    Guid Id,
    Guid AllergenItemId,
    string AllergenLabel,
    Guid? MedicationDefinitionId,
    Guid? TherapeuticClassItemId,
    string MedicationLabel,
    string Severity,
    string? Note,
    string Source,
    bool IsActive);

public sealed record MedicationDoseRuleDto(
    Guid Id,
    Guid MedicationDefinitionId,
    string MedicationLabel,
    string? Route,
    int? MinAgeYears,
    int? MaxAgeYears,
    decimal? MinSingleDose,
    decimal? MaxSingleDose,
    decimal? MaxSingleDosePerKg,
    // The paediatric ceilings (HIS-200). They are shown beside the others because a rule whose limit
    // cannot be read back is a rule nobody can check -- and until this task nothing could set them.
    decimal? MaxDosePerKgPerDay,
    decimal? MaxSingleDosePerBsa,
    Guid? DoseUnitItemId,
    string DoseUnitLabel,
    string Source,
    bool IsActive);

/// <summary>What the engine can actually check right now — shown to clinicians so silence is never read as clearance.</summary>
public sealed record DecisionSupportCoverageDto(
    int ActiveInteractionRules,
    int ActiveCrossReactivityRules,
    int ActiveDoseRules,
    int MedicationsWithATherapeuticClass,
    int TotalMedications);

public sealed record ListDecisionSupportRulesQuery
    : IQuery<Result<DecisionSupportRulesDto>>, IRequirePermission
{
    public string PermissionCode => "emr:decision-support:read";
}

public sealed record DecisionSupportRulesDto(
    IReadOnlyList<DrugInteractionRuleDto> Interactions,
    IReadOnlyList<AllergyCrossReactivityRuleDto> CrossReactivity,
    IReadOnlyList<MedicationDoseRuleDto> DoseRules,
    DecisionSupportCoverageDto Coverage);

public sealed record CreateDrugInteractionRuleCommand(
    string LeftLabel,
    string RightLabel,
    ClinicalAlertSeverity Severity,
    string Effect,
    string Source,
    Guid? LeftMedicationDefinitionId = null,
    Guid? LeftTherapeuticClassItemId = null,
    Guid? RightMedicationDefinitionId = null,
    Guid? RightTherapeuticClassItemId = null,
    string? Management = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:decision-support:manage";
}

public sealed record CreateAllergyCrossReactivityRuleCommand(
    Guid AllergenItemId,
    string AllergenLabel,
    string MedicationLabel,
    ClinicalAlertSeverity Severity,
    string Source,
    Guid? MedicationDefinitionId = null,
    Guid? TherapeuticClassItemId = null,
    string? Note = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:decision-support:manage";
}

public sealed record CreateMedicationDoseRuleCommand(
    Guid MedicationDefinitionId,
    string MedicationLabel,
    string DoseUnitLabel,
    string Source,
    Guid? DoseUnitItemId = null,
    MedicationRoute? Route = null,
    int? MinAgeYears = null,
    int? MaxAgeYears = null,
    decimal? MinSingleDose = null,
    decimal? MaxSingleDose = null,
    decimal? MaxSingleDosePerKg = null,
    // HIS-200. The dose calculator has always taken the strictest of four ceilings, but two of them
    // could only be set from a test: MedicationDoseRule.SetPaediatricLimits had no production caller,
    // so MaxDosePerKgPerDay and MaxSingleDosePerBsa were null on every rule that has ever existed and
    // two of the four clauses in the check were dead code.
    //
    // They arrive here as optional, and the entity's own reason for keeping them out of Create is
    // preserved: a rule still has to set one of the single-dose limits to exist at all. These narrow a
    // rule that already exists; they cannot make one out of nothing.
    //
    // No default value is supplied for either, deliberately. What counts as a safe daily or
    // body-surface-area ceiling is a pharmacy decision per medicine, and shipping an invented number
    // would be worse than shipping none: a wrong limit that fires looks like a checked limit.
    decimal? MaxDosePerKgPerDay = null,
    decimal? MaxSingleDosePerBsa = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:decision-support:manage";
}

/// <summary>Rules are retired, never deleted — a rule that once fired explains an alert someone acted on.</summary>
public sealed record SetDecisionSupportRuleActiveCommand(string RuleType, Guid Id, bool IsActive)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:decision-support:manage";
}

public sealed class CreateDrugInteractionRuleCommandValidator : AbstractValidator<CreateDrugInteractionRuleCommand>
{
    public CreateDrugInteractionRuleCommandValidator()
    {
        RuleFor(x => x.LeftLabel).NotEmpty().MaximumLength(200);
        RuleFor(x => x.RightLabel).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Effect).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.Management).MaximumLength(1000);
        RuleFor(x => x.Source).NotEmpty().MaximumLength(200);
    }
}

public sealed class CreateAllergyCrossReactivityRuleCommandValidator : AbstractValidator<CreateAllergyCrossReactivityRuleCommand>
{
    public CreateAllergyCrossReactivityRuleCommandValidator()
    {
        RuleFor(x => x.AllergenItemId).NotEmpty();
        RuleFor(x => x.AllergenLabel).NotEmpty().MaximumLength(200);
        RuleFor(x => x.MedicationLabel).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Note).MaximumLength(1000);
        RuleFor(x => x.Source).NotEmpty().MaximumLength(200);
    }
}

public sealed class CreateMedicationDoseRuleCommandValidator : AbstractValidator<CreateMedicationDoseRuleCommand>
{
    public CreateMedicationDoseRuleCommandValidator()
    {
        RuleFor(x => x.MedicationDefinitionId).NotEmpty();
        RuleFor(x => x.MedicationLabel).NotEmpty().MaximumLength(200);
        RuleFor(x => x.DoseUnitLabel).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Source).NotEmpty().MaximumLength(200);
        RuleFor(x => x.MinAgeYears).InclusiveBetween(0, 130).When(x => x.MinAgeYears is not null);
        RuleFor(x => x.MaxAgeYears).InclusiveBetween(0, 130).When(x => x.MaxAgeYears is not null);
        RuleFor(x => x.MinSingleDose).GreaterThan(0).When(x => x.MinSingleDose is not null);
        RuleFor(x => x.MaxSingleDose).GreaterThan(0).When(x => x.MaxSingleDose is not null);
        RuleFor(x => x.MaxSingleDosePerKg).GreaterThan(0).When(x => x.MaxSingleDosePerKg is not null);
        RuleFor(x => x.MaxDosePerKgPerDay).GreaterThan(0).When(x => x.MaxDosePerKgPerDay is not null);
        RuleFor(x => x.MaxSingleDosePerBsa).GreaterThan(0).When(x => x.MaxSingleDosePerBsa is not null);
    }
}

public sealed class ListDecisionSupportRulesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListDecisionSupportRulesQuery, Result<DecisionSupportRulesDto>>
{
    public async Task<Result<DecisionSupportRulesDto>> Handle(
        ListDecisionSupportRulesQuery request, CancellationToken cancellationToken)
    {
        var interactions = await dbContext.DrugInteractionRules.AsNoTracking()
            .OrderBy(rule => rule.LeftLabel)
            .Select(rule => new DrugInteractionRuleDto(
                rule.Id, rule.LeftMedicationDefinitionId, rule.LeftTherapeuticClassItemId, rule.LeftLabel,
                rule.RightMedicationDefinitionId, rule.RightTherapeuticClassItemId, rule.RightLabel,
                rule.Severity.ToString(), rule.Effect, rule.Management, rule.Source, rule.IsActive))
            .ToListAsync(cancellationToken);

        var crossReactivity = await dbContext.AllergyCrossReactivityRules.AsNoTracking()
            .OrderBy(rule => rule.AllergenLabel)
            .Select(rule => new AllergyCrossReactivityRuleDto(
                rule.Id, rule.AllergenItemId, rule.AllergenLabel, rule.MedicationDefinitionId,
                rule.TherapeuticClassItemId, rule.MedicationLabel, rule.Severity.ToString(), rule.Note,
                rule.Source, rule.IsActive))
            .ToListAsync(cancellationToken);

        var doseRules = await dbContext.MedicationDoseRules.AsNoTracking()
            .OrderBy(rule => rule.MedicationLabel)
            .Select(rule => new MedicationDoseRuleDto(
                rule.Id, rule.MedicationDefinitionId, rule.MedicationLabel,
                rule.Route == null ? null : rule.Route.ToString(),
                rule.MinAgeYears, rule.MaxAgeYears, rule.MinSingleDose, rule.MaxSingleDose,
                rule.MaxSingleDosePerKg, rule.MaxDosePerKgPerDay, rule.MaxSingleDosePerBsa,
                rule.DoseUnitItemId, rule.DoseUnitLabel, rule.Source, rule.IsActive))
            .ToListAsync(cancellationToken);

        var totalMedications = await dbContext.MedicationDefinitions.AsNoTracking()
            .CountAsync(definition => definition.IsActive, cancellationToken);

        var classified = await dbContext.MedicationDefinitions.AsNoTracking()
            .CountAsync(definition => definition.IsActive && definition.TherapeuticClassItemId != null, cancellationToken);

        var coverage = new DecisionSupportCoverageDto(
            interactions.Count(rule => rule.IsActive),
            crossReactivity.Count(rule => rule.IsActive),
            doseRules.Count(rule => rule.IsActive),
            classified,
            totalMedications);

        return Result.Success(new DecisionSupportRulesDto(interactions, crossReactivity, doseRules, coverage));
    }
}

public sealed class CreateDrugInteractionRuleCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreateDrugInteractionRuleCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateDrugInteractionRuleCommand request, CancellationToken cancellationToken)
    {
        DrugInteractionRule rule;

        try
        {
            rule = DrugInteractionRule.Create(
                request.LeftLabel, request.RightLabel, request.Severity, request.Effect, request.Source,
                request.LeftMedicationDefinitionId, request.LeftTherapeuticClassItemId,
                request.RightMedicationDefinitionId, request.RightTherapeuticClassItemId, request.Management);
        }
        catch (ArgumentException exception)
        {
            return Result.Failure<Guid>(Error.Validation("DecisionSupport.InvalidRule", exception.Message));
        }

        await unitOfWork.Repository<DrugInteractionRule>().AddAsync(rule, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(rule.Id);
    }
}

public sealed class CreateAllergyCrossReactivityRuleCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreateAllergyCrossReactivityRuleCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateAllergyCrossReactivityRuleCommand request, CancellationToken cancellationToken)
    {
        AllergyCrossReactivityRule rule;

        try
        {
            rule = AllergyCrossReactivityRule.Create(
                request.AllergenItemId, request.AllergenLabel, request.MedicationLabel, request.Severity,
                request.Source, request.MedicationDefinitionId, request.TherapeuticClassItemId, request.Note);
        }
        catch (ArgumentException exception)
        {
            return Result.Failure<Guid>(Error.Validation("DecisionSupport.InvalidRule", exception.Message));
        }

        await unitOfWork.Repository<AllergyCrossReactivityRule>().AddAsync(rule, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(rule.Id);
    }
}

public sealed class CreateMedicationDoseRuleCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreateMedicationDoseRuleCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateMedicationDoseRuleCommand request, CancellationToken cancellationToken)
    {
        MedicationDoseRule rule;

        try
        {
            rule = MedicationDoseRule.Create(
                request.MedicationDefinitionId, request.MedicationLabel, request.DoseUnitLabel, request.Source,
                request.DoseUnitItemId, request.Route, request.MinAgeYears, request.MaxAgeYears,
                request.MinSingleDose, request.MaxSingleDose, request.MaxSingleDosePerKg);

            // The wiring this task existed to add (HIS-200). Called only when one of them is given, so
            // a rule that sets neither is untouched rather than written with two explicit nulls.
            // ArgumentOutOfRangeException derives from ArgumentException, so the catch below already
            // covers the setter's own guards against a non-positive limit.
            if (request.MaxDosePerKgPerDay is not null || request.MaxSingleDosePerBsa is not null)
                rule.SetPaediatricLimits(request.MaxDosePerKgPerDay, request.MaxSingleDosePerBsa);
        }
        catch (ArgumentException exception)
        {
            return Result.Failure<Guid>(Error.Validation("DecisionSupport.InvalidRule", exception.Message));
        }

        await unitOfWork.Repository<MedicationDoseRule>().AddAsync(rule, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(rule.Id);
    }
}

public sealed class SetDecisionSupportRuleActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetDecisionSupportRuleActiveCommand, Result>
{
    public async Task<Result> Handle(SetDecisionSupportRuleActiveCommand request, CancellationToken cancellationToken)
    {
        switch (request.RuleType)
        {
            case "interaction":
                return await Toggle<DrugInteractionRule>(request, rule => Set(rule, request.IsActive), cancellationToken);
            case "cross-reactivity":
                return await Toggle<AllergyCrossReactivityRule>(request, rule => Set(rule, request.IsActive), cancellationToken);
            case "dose":
                return await Toggle<MedicationDoseRule>(request, rule => Set(rule, request.IsActive), cancellationToken);
            default:
                return Result.Failure(Error.Validation("DecisionSupport.UnknownRuleType", $"Unknown rule type '{request.RuleType}'."));
        }
    }

    private async Task<Result> Toggle<T>(SetDecisionSupportRuleActiveCommand request, Action<T> apply, CancellationToken cancellationToken)
        where T : Domain.Common.AuditableEntity
    {
        var repository = unitOfWork.Repository<T>();
        var rule = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (rule is null)
            return Result.Failure(Error.NotFound("DecisionSupport.NotFound", "Rule not found."));

        apply(rule);
        repository.Update(rule);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    private static void Set(DrugInteractionRule rule, bool isActive)
    {
        if (isActive)
        {
            rule.Activate();
        }
        else
        {
            rule.Deactivate();
        }
    }

    private static void Set(AllergyCrossReactivityRule rule, bool isActive)
    {
        if (isActive)
        {
            rule.Activate();
        }
        else
        {
            rule.Deactivate();
        }
    }

    private static void Set(MedicationDoseRule rule, bool isActive)
    {
        if (isActive)
        {
            rule.Activate();
        }
        else
        {
            rule.Deactivate();
        }
    }
}
