using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.FacilityBankAccounts.DTOs;

namespace GreenLand.Application.Features.Hr.FacilityBankAccounts.Queries.ListFacilityBankAccounts;

public sealed record ListFacilityBankAccountsQuery(
    Guid? FacilityId = null,
    bool IncludeInactive = false,
    int PageNumber = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<FacilityBankAccountDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:facility-bank-accounts:read";
}
