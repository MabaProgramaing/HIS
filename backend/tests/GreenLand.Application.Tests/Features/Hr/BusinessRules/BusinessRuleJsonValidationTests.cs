using GreenLand.Application.Common.Services;
using GreenLand.Application.Features.Hr.BusinessRules;
using GreenLand.Application.Features.Hr.BusinessRules.Commands.CreateBusinessRuleDefinition;
using GreenLand.Application.Features.Hr.BusinessRules.Commands.UpdateBusinessRuleDefinition;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Tests.Features.Hr.BusinessRules;

/// <summary>
/// A business rule whose condition this system cannot read used to be saved happily and then never fire
/// again, silently (HIS-163).
///
/// <para>
/// The shape of the defect is worth stating because it is not "an exception was swallowed". The evaluator's
/// fallback — an unreadable condition is treated as "did not match" — is <em>correct</em>: one bad admin edit
/// must not crash a running workflow or fire a rule nobody configured. What was wrong is that the writer
/// accepted what the reader could not use, and that the reader said so nowhere. The rule then appears in the
/// list, active and in date, and simply does nothing: <b>a safety rule switched off by a typo, logged
/// nowhere.</b>
/// </para>
/// </summary>
public class BusinessRuleJsonValidationTests
{
    private const string ValidCondition = """{"Field":"Job.Code","Operator":"Equals","Value":"RN"}""";
    private const string ValidActions = """[{"actionType":"RequireCredentialType","value":"Bls"}]""";

    private readonly CreateBusinessRuleDefinitionCommandValidator _create = new();
    private readonly UpdateBusinessRuleDefinitionCommandValidator _update = new();

    // ---- The save path now refuses what the evaluation path cannot use -----------------------------

    [Fact]
    public void AMalformedCondition_IsRefusedWithTheParseErrorInTheMessage()
    {
        var result = _create.Validate(CreateWith(condition: "{not valid json"));

        Assert.False(result.IsValid);

        var failure = Assert.Single(
            result.Errors, e => e.PropertyName == nameof(CreateBusinessRuleDefinitionCommand.ConditionJson));

        // Naming the parse error is the point, not merely refusing. "Invalid condition" tells an
        // administrator to guess; the parser already knows exactly where it stopped reading, and the
        // message carries that through -- here, the character it choked on.
        Assert.Contains("not well-formed JSON", failure.ErrorMessage);
        Assert.Contains("'n'", failure.ErrorMessage);
        Assert.Contains("LineNumber", failure.ErrorMessage);
    }

    [Fact]
    public void AnOperatorTypeThatParsesPerfectlyWell_IsStillRefused()
    {
        // THE case this task exists for, and the one no JSON check would have caught. This is valid JSON.
        // It deserializes without complaint. And "equals" is not "Equals" -- the evaluator's switch is over
        // string literals, so the leaf falls through to `default: return false` on every subject for ever.
        var result = _create.Validate(
            CreateWith(condition: """{"Field":"Job.Code","Operator":"equals","Value":"RN"}"""));

        Assert.False(result.IsValid);

        var failure = Assert.Single(
            result.Errors, e => e.PropertyName == nameof(CreateBusinessRuleDefinitionCommand.ConditionJson));

        Assert.Contains("'equals' is not a supported operator", failure.ErrorMessage);
        Assert.Contains("case-sensitive", failure.ErrorMessage);
        Assert.Contains("Equals", failure.ErrorMessage);
    }

    [Fact]
    public void AnEmptyGroup_IsRefusedBecauseItWouldFireForEverybody()
    {
        // The other direction, and the more dangerous one. An empty AND group is vacuously TRUE, so this
        // rule does not fail to fire -- it fires for every subject in its category. A rule that silently
        // applies to everyone is worse than one that silently applies to no one.
        var result = _create.Validate(CreateWith(condition: """{"Op":"AND","Conditions":[]}"""));

        Assert.False(result.IsValid);

        var failure = Assert.Single(
            result.Errors, e => e.PropertyName == nameof(CreateBusinessRuleDefinitionCommand.ConditionJson));

        Assert.Contains("fire for every subject", failure.ErrorMessage);
    }

    [Theory]
    // Each of these is a shape the evaluator answers false to whatever the context holds.
    [InlineData("""{"Op":"NOT","Conditions":[{"Field":"A","Operator":"Equals","Value":1}]}""", "not a supported group operator")]
    [InlineData("""{"Field":"Job.Code","Value":"RN"}""", "has no 'operator'")]
    [InlineData("""{"Field":"Job.Code","Operator":"Equals"}""", "has no 'value'")]
    [InlineData("""{"Field":"Job.Code","Operator":"In","Value":"RN"}""", "needs an array 'value'")]
    [InlineData("""{"Field":"Job.Code","Operator":"Contains","Value":7}""", "needs a string 'value'")]
    [InlineData("""{"Value":"RN"}""", "neither 'op' nor 'field'")]
    [InlineData("null", "condition is empty")]
    public void EveryConditionThatCanNeverMatch_IsRefusedAndSaysWhy(string condition, string expected)
    {
        var result = _create.Validate(CreateWith(condition: condition));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.ErrorMessage.Contains(expected));
    }

    [Fact]
    public void ANestedProblem_IsReportedWithThePathToIt()
    {
        // A condition is a tree, and an administrator's tree is not two lines long. "Something in here is
        // wrong" is not actionable; the index is.
        var result = _create.Validate(CreateWith(condition: """
            {
              "Op": "AND",
              "Conditions": [
                { "Field": "Job.Code", "Operator": "Equals", "Value": "RN" },
                { "Field": "Job.Grade", "Operator": "AtLeast", "Value": 3 }
              ]
            }
            """));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.ErrorMessage.Contains("condition.conditions[1]"));
    }

    [Fact]
    public void AValidConditionAndActions_Pass()
    {
        Assert.True(_create.Validate(CreateWith()).IsValid);
    }

    [Fact]
    public void TheUpdatePathRefusesExactlyWhatTheCreatePathDoes()
    {
        // Not a duplicate of the create tests: an update that accepted what a create refused would leave
        // the identical hole open one command along, and the two validators are separate classes.
        var badCondition = new UpdateBusinessRuleDefinitionCommand(
            Guid.NewGuid(), "Name", "Category", """{"Field":"A","Operator":"equals","Value":1}""",
            ValidActions, 10, new DateOnly(2026, 1, 1), null);

        var badActions = new UpdateBusinessRuleDefinitionCommand(
            Guid.NewGuid(), "Name", "Category", ValidCondition, "[{}]", 10, new DateOnly(2026, 1, 1), null);

        var good = new UpdateBusinessRuleDefinitionCommand(
            Guid.NewGuid(), "Name", "Category", ValidCondition, ValidActions, 10, new DateOnly(2026, 1, 1), null);

        Assert.False(_update.Validate(badCondition).IsValid);
        Assert.False(_update.Validate(badActions).IsValid);
        Assert.True(_update.Validate(good).IsValid);
    }

    // ---- The actions payload, which fails in its own way --------------------------------------------

    [Theory]
    [InlineData("[{}]", "'actionType' is missing or empty")]
    [InlineData("""[{"action":"Warn","value":"x"}]""", "'actionType' is missing or empty")]
    [InlineData("""[{"actionType":"RequireCredentialType"}]""", "'value' is missing or empty")]
    [InlineData("[]", "contains no actions")]
    [InlineData("""{"actionType":"X","value":"y"}""", "well-formed JSON array")]
    public void AnActionsPayloadNoConsumerCouldMatch_IsRefused(string actions, string expected)
    {
        var result = _create.Validate(CreateWith(actions: actions));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.ErrorMessage.Contains(expected));
    }

    [Fact]
    public void AMisspelledActionPropertyIsWellFormedJson_WhichIsWhyTheCheckGoesPastWellFormedness()
    {
        // Worth its own test because it is the reason the parser is shared rather than a JsonDocument.Parse
        // at the boundary: this payload IS well-formed, and deserializes into a record whose non-nullable
        // string properties are both null. Nothing throws, and no consumer will ever match it.
        Assert.False(
            BusinessRuleActionsParser.TryParse("""[{"Action":"Warn","Val":"x"}]""", out var parsed, out var error));

        Assert.Empty(parsed);
        Assert.NotNull(error);
    }

    // ---- A row that predates the gate is reported, not silently ignored ------------------------------

    [Fact]
    public async Task AnAlreadyStoredMalformedCondition_IsReportedWithTheRulesIdentity()
    {
        // The save path refuses these now, so reaching the evaluator means a row saved before the gate
        // existed, a restore, or a direct database edit. Without this, the only symptom is a rule that is
        // listed, active, in date, and does nothing.
        using var fixture = new SqliteInMemoryFixture();
        var logger = new CapturingLogger<BusinessRuleEvaluationService>();

        var rule = BusinessRuleDefinition.Create(
            "credentialing.rn", "RN needs BLS", "Credentialing.RequiredForJob",
            "{not valid json", ValidActions, 10, new DateOnly(2026, 1, 1), null);
        rule.Activate();

        fixture.DbContext.BusinessRuleDefinitions.Add(rule);
        await fixture.DbContext.SaveChangesAsync(CancellationToken.None);
        fixture.DbContext.ChangeTracker.Clear();

        var actions = await new BusinessRuleEvaluationService(fixture.DbContext, logger).EvaluateAsync(
            "Credentialing.RequiredForJob",
            new Dictionary<string, object?> { ["Job.Code"] = "RN" },
            new DateOnly(2026, 6, 1),
            CancellationToken.None);

        // Still non-fatal, and still declines to fire: one bad row must not break the category.
        Assert.Empty(actions);

        var warning = Assert.Single(logger.Entries, e => e.Level == LogLevel.Warning);

        // The identity is the whole value of the log line -- "a condition failed to parse" sends somebody
        // looking through every rule in the system.
        Assert.Contains(rule.Id.ToString(), warning.Message);
        Assert.Contains("RN needs BLS", warning.Message);
        Assert.Contains("not well-formed JSON", warning.Message);
    }

    [Fact]
    public async Task AStoredConditionThatCannotMatch_IsReportedEvenThoughNothingThrows()
    {
        // The unsupported-operator case again, this time from the reading side. Nothing throws here at all:
        // the JSON parses, the tree is built, and the leaf simply never matches. A catch-based report would
        // never have seen it.
        using var fixture = new SqliteInMemoryFixture();
        var logger = new CapturingLogger<BusinessRuleEvaluationService>();

        var rule = BusinessRuleDefinition.Create(
            "credentialing.rn", "RN needs BLS", "Credentialing.RequiredForJob",
            """{"Field":"Job.Code","Operator":"equals","Value":"RN"}""",
            ValidActions, 10, new DateOnly(2026, 1, 1), null);
        rule.Activate();

        fixture.DbContext.BusinessRuleDefinitions.Add(rule);
        await fixture.DbContext.SaveChangesAsync(CancellationToken.None);
        fixture.DbContext.ChangeTracker.Clear();

        var actions = await new BusinessRuleEvaluationService(fixture.DbContext, logger).EvaluateAsync(
            "Credentialing.RequiredForJob",
            new Dictionary<string, object?> { ["Job.Code"] = "RN" },
            new DateOnly(2026, 6, 1),
            CancellationToken.None);

        Assert.Empty(actions);

        var warning = Assert.Single(logger.Entries, e => e.Level == LogLevel.Warning);
        Assert.Contains("not a supported operator", warning.Message);
    }

    [Fact]
    public async Task AGoodRuleStillFires_AndNothingIsLogged()
    {
        // The other half of every guard: it has to not fire on the working case. A validator that refuses
        // valid conditions, or a log line that appears on every evaluation, both get switched off.
        using var fixture = new SqliteInMemoryFixture();
        var logger = new CapturingLogger<BusinessRuleEvaluationService>();

        var rule = BusinessRuleDefinition.Create(
            "credentialing.rn", "RN needs BLS", "Credentialing.RequiredForJob",
            ValidCondition, ValidActions, 10, new DateOnly(2026, 1, 1), null);
        rule.Activate();

        fixture.DbContext.BusinessRuleDefinitions.Add(rule);
        await fixture.DbContext.SaveChangesAsync(CancellationToken.None);
        fixture.DbContext.ChangeTracker.Clear();

        var actions = await new BusinessRuleEvaluationService(fixture.DbContext, logger).EvaluateAsync(
            "Credentialing.RequiredForJob",
            new Dictionary<string, object?> { ["Job.Code"] = "RN" },
            new DateOnly(2026, 6, 1),
            CancellationToken.None);

        var action = Assert.Single(actions);
        Assert.Equal("RequireCredentialType", action.ActionType);
        Assert.Equal("Bls", action.Value);
        Assert.Empty(logger.Entries);
    }

    // ---- The two halves must not drift apart --------------------------------------------------------

    [Fact]
    public void EveryOperatorTheValidatorAccepts_IsOneTheEvaluatorActuallyImplements()
    {
        // SupportedOperators is a list beside a switch statement, which is a drift risk by construction.
        // This is the test that makes the pair honest: every accepted name must be a name the evaluator
        // answers with, rather than falling through its default.
        // For each operator, a case that MUST be true. Demanding a true answer is what makes this a real
        // guard: an operator that is advertised but not implemented falls through the evaluator's default
        // and can only ever return false, so it cannot fake its way past this.
        var cases = new Dictionary<string, (string Value, object? Context)>(StringComparer.Ordinal)
        {
            ["Equals"] = ("1", 1),
            ["NotEquals"] = ("1", 2),
            ["Contains"] = ("\"ell\"", "hello"),
            ["In"] = ("[1,2]", 2),
            ["GreaterThan"] = ("1", 2),
            ["GreaterThanOrEqual"] = ("1", 1),
            ["LessThan"] = ("2", 1),
            ["LessThanOrEqual"] = ("1", 1)
        };

        // If an operator is added to the set and not here, this fails rather than quietly testing less.
        Assert.Equal(
            RuleConditionEvaluator.SupportedOperators.Order(StringComparer.Ordinal),
            cases.Keys.Order(StringComparer.Ordinal));

        foreach (var (@operator, (value, contextValue)) in cases)
        {
            var condition = "{\"Field\":\"F\",\"Operator\":\"" + @operator + "\",\"Value\":" + value + "}";

            Assert.True(
                RuleConditionEvaluator.TryValidate(condition, out var error),
                $"'{@operator}' is advertised as supported but the validator refused it: {error}");

            var matched = RuleConditionEvaluator.Evaluate(
                condition, new Dictionary<string, object?> { ["F"] = contextValue }, out var problem);

            Assert.Null(problem);
            Assert.True(matched, $"'{@operator}' is advertised as supported but could not match anything.");
        }
    }

    [Fact]
    public void EvaluateStillAnswersExactlyWhatItAlwaysDid_EvenForAConditionItReportsAProblemWith()
    {
        // The deliberate limit of this change, asserted so it cannot be widened by accident. An unknown
        // group operator is evaluated as AND today; reporting it must not also turn the rule off, because
        // a logging change may not silently alter what an existing stored rule decides.
        const string evaluatedAsAnd = """
            {"Op":"NOT","Conditions":[{"Field":"F","Operator":"Equals","Value":"x"}]}
            """;

        var matched = RuleConditionEvaluator.Evaluate(
            evaluatedAsAnd, new Dictionary<string, object?> { ["F"] = "x" }, out var problem);

        Assert.True(matched);
        Assert.NotNull(problem);
    }

    // ---- Helpers ------------------------------------------------------------------------------------

    private static CreateBusinessRuleDefinitionCommand CreateWith(
        string condition = ValidCondition, string actions = ValidActions) =>
        new("credentialing.rn", "RN needs BLS", "Credentialing.RequiredForJob",
            condition, actions, 10, new DateOnly(2026, 1, 1), null);

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));
    }
}
