using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Delegations.Queries.ListWorkflowAssignableUsers;

public sealed class ListWorkflowAssignableUsersQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListWorkflowAssignableUsersQuery, Result<IReadOnlyList<WorkflowAssignableUserDto>>>
{
    public async Task<Result<IReadOnlyList<WorkflowAssignableUserDto>>> Handle(
        ListWorkflowAssignableUsersQuery request, CancellationToken cancellationToken)
    {
        var users = await dbContext.AppUsers.AsNoTracking()
            .Where(u => u.IsActive)
            .OrderBy(u => u.Username)
            .Select(u => new WorkflowAssignableUserDto(u.Id, u.Username))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<WorkflowAssignableUserDto>>(users);
    }
}
