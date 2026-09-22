using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Companies.DTOs;

namespace GreenLand.Application.Features.Billing.Companies.Queries.ListCompanies;

public sealed record ListCompaniesQuery(bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<CompanyDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:companies:read";
}
