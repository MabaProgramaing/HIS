using GreenLand.Application.Common.Services;

namespace GreenLand.Application.Tests.Common.Services;

public class RuleConditionEvaluatorTests
{
    [Fact]
    public void Evaluate_NullOrEmptyJson_ReturnsFalse()
    {
        Assert.False(RuleConditionEvaluator.Evaluate(null, new Dictionary<string, object?>()));
        Assert.False(RuleConditionEvaluator.Evaluate("   ", new Dictionary<string, object?>()));
    }

    [Fact]
    public void Evaluate_MalformedJson_ReturnsFalseInsteadOfThrowing()
    {
        var result = RuleConditionEvaluator.Evaluate("{not valid json", new Dictionary<string, object?>());

        Assert.False(result);
    }

    [Theory]
    [InlineData(4999, true)]
    [InlineData(5000, false)]
    [InlineData(5001, false)]
    public void Evaluate_LessThanOnAmount_MatchesOnlyBelowThreshold(decimal proposedSalary, bool expected)
    {
        const string json = """{"Field":"ProposedSalary","Operator":"LessThan","Value":5000}""";
        var context = new Dictionary<string, object?> { ["ProposedSalary"] = proposedSalary };

        Assert.Equal(expected, RuleConditionEvaluator.Evaluate(json, context));
    }

    [Fact]
    public void Evaluate_AndGroup_RequiresAllChildrenTrue()
    {
        const string json = """
            {
              "Op": "AND",
              "Conditions": [
                { "Field": "ProposedSalary", "Operator": "GreaterThanOrEqual", "Value": 5000 },
                { "Field": "Department", "Operator": "Equals", "Value": "Finance" }
              ]
            }
            """;

        var matching = new Dictionary<string, object?> { ["ProposedSalary"] = 6000m, ["Department"] = "Finance" };
        var nonMatching = new Dictionary<string, object?> { ["ProposedSalary"] = 6000m, ["Department"] = "Nursing" };

        Assert.True(RuleConditionEvaluator.Evaluate(json, matching));
        Assert.False(RuleConditionEvaluator.Evaluate(json, nonMatching));
    }

    [Fact]
    public void Evaluate_OrGroup_MatchesWhenAnyChildTrue()
    {
        const string json = """
            {
              "Op": "OR",
              "Conditions": [
                { "Field": "Category", "Operator": "Equals", "Value": "Bls" },
                { "Field": "Category", "Operator": "Equals", "Value": "Acls" }
              ]
            }
            """;

        Assert.True(RuleConditionEvaluator.Evaluate(json, new Dictionary<string, object?> { ["Category"] = "Acls" }));
        Assert.False(RuleConditionEvaluator.Evaluate(json, new Dictionary<string, object?> { ["Category"] = "Pals" }));
    }

    [Fact]
    public void Evaluate_InOperator_MatchesAnyArrayMember()
    {
        const string json = """{"Field":"JobCode","Operator":"In","Value":["ICU-RN","ER-RN"]}""";

        Assert.True(RuleConditionEvaluator.Evaluate(json, new Dictionary<string, object?> { ["JobCode"] = "ER-RN" }));
        Assert.False(RuleConditionEvaluator.Evaluate(json, new Dictionary<string, object?> { ["JobCode"] = "WARD-RN" }));
    }

    [Fact]
    public void Evaluate_MissingContextField_ReturnsFalseRatherThanThrowing()
    {
        const string json = """{"Field":"DoesNotExist","Operator":"GreaterThan","Value":1}""";

        Assert.False(RuleConditionEvaluator.Evaluate(json, new Dictionary<string, object?>()));
    }
}
