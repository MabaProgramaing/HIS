using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Companies.Commands.SetCompanyReportingCurrency;

/// <summary>Sets, or with null clears, the extra currency this company's financial statements are also shown
/// translated into (spec §44 Reporting Currency).</summary>
public sealed record SetCompanyReportingCurrencyCommand(Guid Id, string? CurrencyCode) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:companies:write";
}
