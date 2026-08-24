using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Fppe.Commands.RecordFppeProgress;

public sealed record RecordFppeProgressCommand(Guid Id, int CasesReviewed, string? Results, string? Conditions) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:fppe:write";
}
