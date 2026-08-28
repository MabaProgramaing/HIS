using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Cheques.Commands.CancelCheque;

/// <summary>Voids a cheque before it clears. <see cref="FiscalPeriodId"/>/<see cref="CancelDate"/>
/// are only required when the cheque had already posted (an outgoing cheque, always) -- an incoming
/// cheque cancelled before it's ever deposited has nothing to reverse, so they're ignored.</summary>
public sealed record CancelChequeCommand(Guid ChequeId, Guid? FiscalPeriodId, DateOnly? CancelDate, string? Description)
    : ICommand<Result<Guid?>>, IRequirePermission
{
    public string PermissionCode => "billing:cheques:write";
}
