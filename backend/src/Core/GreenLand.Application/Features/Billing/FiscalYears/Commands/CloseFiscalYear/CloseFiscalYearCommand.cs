using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.FiscalYears.Commands.CloseFiscalYear;

/// <summary>Closes a fiscal year (spec §117 Year-End Closing). If the year has any Revenue or
/// Expense activity, first posts one Closing Journal Entry into the year's last fiscal period --
/// Dr every Revenue account for its full-year balance (zeroing it), Cr every Expense account for
/// its full-year balance (zeroing it), and a Dr/Cr plug against <see cref="RetainedEarningsAccountId"/>
/// for the difference (Revenue Closing + Expense Closing + Retained Earnings Transfer, spec §117,
/// folded into one entry the same way a Sale's disposal and gain/loss are one entry rather than
/// several named steps). Only then is the fiscal year itself marked Closed.</summary>
public sealed record CloseFiscalYearCommand(Guid Id, Guid RetainedEarningsAccountId, DateOnly ClosingEntryDate)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:fiscal-years:write";
}
