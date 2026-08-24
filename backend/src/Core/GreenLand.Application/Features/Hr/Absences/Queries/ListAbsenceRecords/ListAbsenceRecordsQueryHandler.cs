using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Absences.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Absences.Queries.ListAbsenceRecords;

public sealed class ListAbsenceRecordsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListAbsenceRecordsQuery, Result<IReadOnlyList<AbsenceRecordDto>>>
{
    public async Task<Result<IReadOnlyList<AbsenceRecordDto>>> Handle(ListAbsenceRecordsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.AbsenceRecords.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(a => a.EmployeeId == request.EmployeeId);

        if (request.AbsenceType is not null)
            query = query.Where(a => a.AbsenceType == request.AbsenceType);

        if (request.DateFrom is not null)
            query = query.Where(a => a.AbsenceDate >= request.DateFrom);

        if (request.DateTo is not null)
            query = query.Where(a => a.AbsenceDate <= request.DateTo);

        var joined =
            from a in query
            join e in dbContext.Employees.AsNoTracking() on a.EmployeeId equals e.Id
            join escalator in dbContext.Employees.AsNoTracking() on a.EscalatedBy equals escalator.Id into escalators
            from escalator in escalators.DefaultIfEmpty()
            orderby a.AbsenceDate descending
            select new AbsenceRecordDto(
                a.Id, a.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, a.AbsenceDate, a.AbsenceType.ToString(),
                a.AttendanceRecordId, a.LeaveRequestId, a.Notes, a.IsEscalated, a.EscalatedAt, a.EscalatedBy,
                escalator == null ? null : escalator.Name.FirstName + " " + escalator.Name.LastName, a.EscalationNotes);

        var records = await joined.ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<AbsenceRecordDto>>(records);
    }
}
