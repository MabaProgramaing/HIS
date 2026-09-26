using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Tax.Commands.CreateTaxCode;

public sealed record CreateTaxCodeCommand(string Code, string Name, decimal Rate, DateOnly EffectiveFrom, DateOnly? EffectiveTo)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:tax-codes:write";
}
