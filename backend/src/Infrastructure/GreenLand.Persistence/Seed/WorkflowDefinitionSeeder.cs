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
        await SeedEntityTypesAsync(dbContext, cancellationToken);

        var exists = await dbContext.PlatformWorkflowDefinitions
    .AnyAsync(d => d.Code == "hr-leave-approval", cancellationToken);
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

    /// <summary>The starter entity-type catalog (spec §9); admins extend it from the definitions screen.</summary>
    private static async Task SeedEntityTypesAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken)
    {
        (string Module, string Code, string DisplayName)[] catalog =
        [
            ("hr", "LeaveRequest", "Leave Request"),
            ("hr", "OvertimeRequest", "Overtime Request"),
            ("hr", "EmployeeTransfer", "Employee Transfer"),
            ("inventory", "PurchaseOrder", "Purchase Order"),
            ("inventory", "WarehouseTransfer", "Warehouse Transfer"),
            ("inventory", "StockAdjustment", "Stock Adjustment"),
            ("emr", "RecordCorrection", "Record Correction"),
        ];

        var existing = await dbContext.WorkflowEntityTypes.AsNoTracking()
            .Select(t => t.SourceModule + "/" + t.Code)
            .ToListAsync(cancellationToken);

        var missing = catalog
            .Where(entry => !existing.Contains(entry.Module + "/" + entry.Code))
            .Select(entry => WorkflowEntityType.Create(entry.Module, entry.Code, entry.DisplayName))
            .ToList();

        if (missing.Count > 0)
        {
            dbContext.WorkflowEntityTypes.AddRange(missing);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}
