namespace GreenLand.Domain.Entities.Hr;

using GreenLand.Domain.Common;

/// <summary>
/// The Business Rule Engine's declarative rule (spec §101) -- a <see cref="ConditionJson"/> tree (the same
/// shape <c>RuleConditionEvaluator</c> evaluates for <see cref="WorkflowStepDefinition.ConditionJson"/>)
/// that, when true for a given category and as-of date, fires one or more <see cref="ActionsJson"/> actions.
/// This pass only implements real consumption of the <c>"RequireCredentialType"</c> action (see
/// <c>GetJobCredentialRequirementsQuery</c>); other action types can be stored but nothing evaluates them yet.
/// Editing an active rule is refused -- <see cref="Update"/> only works while <see cref="IsActive"/> is
/// false, the same "can't edit a published definition" rule <see cref="WorkflowDefinition"/> uses, so a rule
/// that already fired for real decisions is never silently rewritten; to change one, deactivate it and
/// create a new <see cref="Version"/>.
/// </summary>
public sealed class BusinessRuleDefinition : AuditableEntity
{
    public string Key { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string Category { get; private set; } = null!;

    public string ConditionJson { get; private set; } = null!;

    public string ActionsJson { get; private set; } = null!;

    public int Priority { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }

    public DateOnly? EffectiveTo { get; private set; }

    public bool IsActive { get; private set; }

    public int Version { get; private set; }

    private BusinessRuleDefinition()
    {
    }

    public static BusinessRuleDefinition Create(
        string key, string name, string category, string conditionJson, string actionsJson,
        int priority, DateOnly effectiveFrom, DateOnly? effectiveTo)
    {
        Validate(key, name, category, conditionJson, actionsJson, effectiveFrom, effectiveTo);

        return new BusinessRuleDefinition
        {
            Key = key.Trim(),
            Name = name.Trim(),
            Category = category.Trim(),
            ConditionJson = conditionJson,
            ActionsJson = actionsJson,
            Priority = priority,
            EffectiveFrom = effectiveFrom,
            EffectiveTo = effectiveTo,
            IsActive = false,
            Version = 1
        };
    }

    public void Update(string name, string category, string conditionJson, string actionsJson, int priority, DateOnly effectiveFrom, DateOnly? effectiveTo)
    {
        if (IsActive)
            throw new InvalidOperationException("Cannot edit an active business rule. Deactivate it and create a new version instead.");

        Validate(Key, name, category, conditionJson, actionsJson, effectiveFrom, effectiveTo);

        Name = name.Trim();
        Category = category.Trim();
        ConditionJson = conditionJson;
        ActionsJson = actionsJson;
        Priority = priority;
        EffectiveFrom = effectiveFrom;
        EffectiveTo = effectiveTo;
        Version += 1;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;

    private static void Validate(string key, string name, string category, string conditionJson, string actionsJson, DateOnly effectiveFrom, DateOnly? effectiveTo)
    {
        if (string.IsNullOrWhiteSpace(key))
            throw new ArgumentException("Rule key is required.", nameof(key));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Rule name is required.", nameof(name));

        if (string.IsNullOrWhiteSpace(category))
            throw new ArgumentException("Rule category is required.", nameof(category));

        if (string.IsNullOrWhiteSpace(conditionJson))
            throw new ArgumentException("A condition is required.", nameof(conditionJson));

        if (string.IsNullOrWhiteSpace(actionsJson))
            throw new ArgumentException("At least one action is required.", nameof(actionsJson));

        if (effectiveTo is not null && effectiveTo < effectiveFrom)
            throw new ArgumentException("Effective-to date cannot be before the effective-from date.", nameof(effectiveTo));
    }
}
