using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.CurrencyRevaluation.Commands.RunCurrencyRevaluation;

/// <summary>Revalues one account's foreign-currency exposure as of a period end (spec §46 Period-End
/// Currency Revaluation) and posts the Debit-minus-Credit change as either an Unrealized FX Gain or
/// an Unrealized FX Loss -- whichever the sign calls for, never both. The caller names both accounts
/// up front (like a Sales/Purchase Invoice's own explicit accounts) since Gain and Loss are
/// conventionally two different P&amp;L accounts, not one shared "FX" account posted to on either side.</summary>
/// <param name="CompanyId">Revalue one group company's exposure on the account (spec §47): only its lines count and the
/// adjustment is booked to it. Null revalues the account as a whole, as before.</param>
public sealed record RunCurrencyRevaluationCommand(
    Guid AccountId, string CurrencyCode, Guid FiscalPeriodId, DateOnly PeriodEndDate, Guid GainAccountId, Guid LossAccountId,
    Guid? CompanyId = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:currency-revaluation:write";
}
