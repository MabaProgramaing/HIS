using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Absences;

/// <summary>
/// The Absence Management classifier (spec §49) -- a real, synchronously-callable engine (matching
/// <c>AttendanceRecalculationRunner</c>/<c>RosterConflictDetector</c>), not a fake background job. For each
/// date in range, classifies automatically from data this build actually has:
/// <see cref="AbsenceType.ApprovedLeave"/> when an Approved <see cref="LeaveRequest"/> covers the date;
/// otherwise <see cref="AbsenceType.NoShow"/> for a fully-absent <see cref="AttendanceRecord.IsAbsent"/> day,
/// <see cref="AbsenceType.PartialAbsence"/> for a day with only one of check-in/check-out
/// (<see cref="AttendanceRecord.HasMissingPunch"/>), or <see cref="AbsenceType.RosterAbsence"/> for a day a
/// <see cref="RosterEntry"/> scheduled this employee but no <see cref="AttendanceRecord"/> exists at all --
/// distinguishing a recurring-<see cref="EmployeeShiftAssignment"/> no-show from a specific-date roster
/// no-show, the two different scheduling mechanisms this build has. <see cref="AbsenceType.UnauthorizedAbsence"/>
/// and <see cref="AbsenceType.SickLeaveUnconfirmed"/> are deliberately never auto-assigned -- whether an
/// absence is "unauthorized" versus "pending a doctor's note" is an HR judgment call, made via
/// <see cref="AbsenceRecord.Reclassify"/> after the fact, not something this data can determine on its own.
/// Never overwrites an <see cref="AbsenceRecord"/> that already exists for a date, so it's always safe to
/// re-run without clobbering an HR reclassification.
/// </summary>
public static class AbsenceReconciliationRunner
{
    public static async Task<int> ReconcileAsync(
        IUnitOfWork unitOfWork, IApplicationDbContext dbContext, Guid employeeId, DateOnly dateFrom, DateOnly dateTo, CancellationToken cancellationToken)
    {
        var existingDates = await dbContext.AbsenceRecords.AsNoTracking()
            .Where(a => a.EmployeeId == employeeId && a.AbsenceDate >= dateFrom && a.AbsenceDate <= dateTo)
            .Select(a => a.AbsenceDate)
            .ToListAsync(cancellationToken);
        var existingDateSet = existingDates.ToHashSet();

        var attendanceRecords = await dbContext.AttendanceRecords.AsNoTracking()
            .Where(r => r.EmployeeId == employeeId && r.AttendanceDate >= dateFrom && r.AttendanceDate <= dateTo)
            .ToListAsync(cancellationToken);
        var attendanceByDate = attendanceRecords.ToDictionary(r => r.AttendanceDate);

        var approvedLeaves = await dbContext.LeaveRequests.AsNoTracking()
            .Where(l => l.EmployeeId == employeeId && l.Status == LeaveRequestStatus.Approved && l.StartDate <= dateTo && l.EndDate >= dateFrom)
            .ToListAsync(cancellationToken);

        var rosterDates = await dbContext.RosterEntries.AsNoTracking()
            .Where(e => e.EmployeeId == employeeId && e.EntryDate >= dateFrom && e.EntryDate <= dateTo)
            .Select(e => e.EntryDate)
            .ToListAsync(cancellationToken);
        var rosterDateSet = rosterDates.ToHashSet();

        var createdCount = 0;
        var repository = unitOfWork.Repository<AbsenceRecord>();

        for (var date = dateFrom; date <= dateTo; date = date.AddDays(1))
        {
            if (existingDateSet.Contains(date))
                continue;

            var approvedLeave = approvedLeaves.FirstOrDefault(l => l.StartDate <= date && l.EndDate >= date);
            attendanceByDate.TryGetValue(date, out var attendanceRecord);

            AbsenceType? absenceType = null;

            if (approvedLeave is not null)
                absenceType = AbsenceType.ApprovedLeave;
            else if (attendanceRecord is { IsAbsent: true })
                absenceType = AbsenceType.NoShow;
            else if (attendanceRecord is { HasMissingPunch: true })
                absenceType = AbsenceType.PartialAbsence;
            else if (attendanceRecord is null && rosterDateSet.Contains(date))
                absenceType = AbsenceType.RosterAbsence;

            if (absenceType is null)
                continue;

            var record = AbsenceRecord.Create(employeeId, date, absenceType.Value, attendanceRecord?.Id, approvedLeave?.Id, null);
            await repository.AddAsync(record, cancellationToken);
            createdCount++;
        }

        return createdCount;
    }
}
