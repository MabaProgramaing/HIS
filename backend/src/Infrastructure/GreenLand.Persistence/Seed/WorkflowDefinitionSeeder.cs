using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Persistence.Seed;

/// <summary>
/// Seeds and publishes the platform's first onboarded workflow: HR leave approval, routed to the
/// requester's direct manager from org data (spec J.1). Idempotent — the definition is created
/// once and never overwritten, so later revisions happen through the definitions admin screen as
/// new versions.
/// </summary>
public static class WorkflowDefinitionSeeder
{
    private const string HrLeaveApprovalSteps = """
        {
          "start": "managerApproval",
          "steps": [
            {
              "key": "managerApproval",
              "type": "Approval",
              "name": "Direct manager approval",
              "taskTitle": "Approve leave request for {{employeeName}}",
              "assignee": { "resolver": "DirectManager", "contextKey": "employeeId" },
              "policy": "Any",
              "disallowSelfApproval": true,
              "slaHours": 48,
              "reminderAtPercent": 50,
              "next": "done"
            },
            { "key": "done", "type": "Terminal", "outcome": "Completed" }
          ]
        }
        """;

    public static async Task SeedAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken = default)
    {
        var exists = await dbContext.PlatformWorkflowDefinitions.AnyAsync(d => d.Code == "hr-leave-approval", cancellationToken);
        if (exists)
            return;

        // Ordered by Id (time-ordered Guid v7) rather than CreatedAt — SQLite, used by the test
        // fixture, cannot ORDER BY DateTimeOffset columns.
        var publisher = await dbContext.AppUsers.AsNoTracking()
            .OrderBy(u => u.Id)
            .Select(u => (Guid?)u.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (publisher is null)
            return;

        var definition = WorkflowDefinition.Create(
            "hr-leave-approval", "HR Leave Approval", "hr", "LeaveRequest",
            "Routes a submitted leave request to the requester's direct manager. HR finalizes the request after approval.");
        dbContext.PlatformWorkflowDefinitions.Add(definition);

        var version = WorkflowDefinitionVersion.Create(definition.Id, 1, HrLeaveApprovalSteps, "Seeded initial version.");
        version.Publish(publisher.Value, DateTimeOffset.UtcNow);
        dbContext.WorkflowDefinitionVersions.Add(version);

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
