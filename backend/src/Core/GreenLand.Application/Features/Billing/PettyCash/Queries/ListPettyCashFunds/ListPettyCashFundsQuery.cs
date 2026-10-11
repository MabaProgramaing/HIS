using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PettyCash.DTOs;

namespace GreenLand.Application.Features.Billing.PettyCash.Queries.ListPettyCashFunds;

/// <summary>CompanyId is forced to the caller's own assigned data scope where a restriction applies (spec §60),
/// regardless of what is asked for here.</summary>
public sealed record ListPettyCashFundsQuery(bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<PettyCashFundDto>>>, IRequirePermission, ICompanyScopedQuery
{
    public string PermissionCode => "billing:petty-cash:read";

    public Guid? CompanyId { get; set; }
}
