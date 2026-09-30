using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.CurrencyRevaluation.DTOs;

namespace GreenLand.Application.Features.Billing.CurrencyRevaluation.Queries.ListCurrencyRevaluations;

/// <param name="AccountId">Optional -- narrows the history to one account's own past runs.</param>
public sealed record ListCurrencyRevaluationsQuery(Guid? AccountId = null) : IQuery<Result<IReadOnlyList<CurrencyRevaluationDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:currency-revaluation:read";
}
