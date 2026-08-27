namespace GreenLand.Application.Features.Hr.BusinessRules;

/// <summary>
/// The Business Rule Engine's runtime (spec §101) -- a plain injected Application service, the read-side
/// counterpart to <c>IWorkflowRuntime</c>. This pass only implements real consumption of the
/// <c>"RequireCredentialType"</c> action type (see <c>GetJobCredentialRequirementsQuery</c>); other action
/// types can be authored via the admin CRUD but nothing evaluates them yet.
/// </summary>
public interface IBusinessRuleEvaluationService
{
    /// <summary>Every action fired by an active, in-effect rule in <paramref name="category"/> whose
    /// condition matches <paramref name="context"/>, ordered by rule <c>Priority</c>.</summary>
    Task<IReadOnlyList<BusinessRuleActionDto>> EvaluateAsync(
        string category, IReadOnlyDictionary<string, object?> context, DateOnly asOfDate, CancellationToken cancellationToken);
}
