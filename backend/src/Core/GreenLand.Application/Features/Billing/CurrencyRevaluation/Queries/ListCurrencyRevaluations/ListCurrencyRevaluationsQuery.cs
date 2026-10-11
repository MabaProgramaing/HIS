using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.CurrencyRevaluation.DTOs;

namespace GreenLand.Application.Features.Billing.CurrencyRevaluation.Queries.ListCurrencyRevaluations;

/// <param name="AccountId">Optional -- narrows the history to one account's own past runs.</param>
/// <remarks>CompanyId is forced to the caller's own assigned data scope where a restriction applies (spec §60).</remarks>
public sealed record ListCurrencyRevaluationsQuery(Guid? AccountId = null) : IQuery<Result<IReadOnlyList<CurrencyRevaluationDto>>>, IRequirePermission, ICompanyScopedQuery
{
    public string PermissionCode => "billing:currency-revaluation:read";

    public Guid? CompanyId { get; set; }
}
