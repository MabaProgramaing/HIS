using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Absences.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Absences.Queries.ListAbsenceRecords;

public sealed record ListAbsenceRecordsQuery(Guid? EmployeeId, AbsenceType? AbsenceType, DateOnly? DateFrom, DateOnly? DateTo)
    : IQuery<Result<IReadOnlyList<AbsenceRecordDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:absences:read";
}
