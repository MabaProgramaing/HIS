using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Cheques.DTOs;

namespace GreenLand.Application.Features.Billing.Cheques.Queries.ListCheques;

public sealed record ListChequesQuery(Guid? BankAccountId, string? Direction) : IQuery<Result<IReadOnlyList<ChequeDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:cheques:read";
}
