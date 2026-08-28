using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.OnCall.Commands.CreateOnCallAssignment;

/// <summary>Also enforces the spec §12.4 "prevent overlapping incompatible assignments" rule -- confirmed
/// via grep to have had no overlap check at all before this: an employee could be double-booked onto two
/// on-call windows that overlap in time.</summary>
public sealed class CreateOnCallAssignmentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateOnCallAssignmentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateOnCallAssignmentCommand request, CancellationToken cancellationToken)
    {
        var employeeExists = await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken) is not null;

        if (!employeeExists)
            return Result.Failure<Guid>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        var orgUnitExists = await unitOfWork.Repository<OrgUnit>().GetByIdAsync(request.OrgUnitId, cancellationToken) is not null;

        if (!orgUnitExists)
            return Result.Failure<Guid>(Error.NotFound("OrgUnit.NotFound", $"Org unit '{request.OrgUnitId}' was not found."));

        if (request.BackupEmployeeId is not null)
        {
            var backupExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.BackupEmployeeId, cancellationToken);

            if (!backupExists)
                return Result.Failure<Guid>(Error.Validation("OnCallAssignment.InvalidBackupEmployee", "The specified backup employee does not exist."));
        }

        // Materialized then filtered client-side: the SQLite test provider cannot translate a
        // DateTimeOffset range comparison inside Any() (unlike Npgsql in production), and this
        // employee's own on-call window count is always small enough for that to be cheap either way.
        var existingWindows = await dbContext.OnCallAssignments.AsNoTracking()
            .Where(a => a.EmployeeId == request.EmployeeId)
            .Select(a => new { a.ScheduledStart, a.ScheduledEnd })
            .ToListAsync(cancellationToken);

        var hasOverlap = existingWindows.Any(w => w.ScheduledStart < request.ScheduledEnd && w.ScheduledEnd > request.ScheduledStart);

        if (hasOverlap)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "OnCallAssignment.OverlapsExistingAssignment", "This employee already has an on-call assignment overlapping this window."));
        }

        var assignment = OnCallAssignment.Create(
            request.EmployeeId, request.OrgUnitId, request.Type, request.ScheduledStart, request.ScheduledEnd,
            request.Priority, request.BackupEmployeeId);

        await unitOfWork.Repository<OnCallAssignment>().AddAsync(assignment, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(assignment.Id);
    }
}
