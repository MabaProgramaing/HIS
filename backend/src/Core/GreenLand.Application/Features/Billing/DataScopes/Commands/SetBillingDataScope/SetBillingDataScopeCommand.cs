using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.DataScopes.Commands.SetBillingDataScope;

/// <summary>Restricts (or with both null, clears) a user's own billing document lists to a branch and/or
/// company (spec §60 Data Scope Permissions). Creates the assignment if the user has none yet.</summary>
public sealed record SetBillingDataScopeCommand(Guid UserId, Guid? BranchId, Guid? CompanyId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:data-scope:manage";
}
