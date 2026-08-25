using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Employees.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Mss.Profile;

/// <summary>
/// MSS (spec §91). "Team" is the caller's direct reports, one level -- <see cref="Domain.Entities.Hr.Employee.CurrentManagerId"/>
/// equals the resolved manager's own employee id (see <c>ICurrentEmployeeResolver.ResolveManagerTeamAsync</c>).
/// Every list here is scoped this same way; every approval action additionally re-verifies the specific
/// target employee is actually a direct report before acting -- never trusting the id alone.
/// </summary>
public sealed record MssGetTeamProfileQuery : IQuery<Result<List<EmployeeDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:mss:access";
}

public sealed class MssGetTeamProfileQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<MssGetTeamProfileQuery, Result<List<EmployeeDto>>>
{
    public async Task<Result<List<EmployeeDto>>> Handle(MssGetTeamProfileQuery request, CancellationToken cancellationToken)
    {
        var teamResult = await employeeResolver.ResolveManagerTeamAsync(cancellationToken);

        if (teamResult.IsFailure)
            return Result.Failure<List<EmployeeDto>>(teamResult.FirstError);

        var teamIds = teamResult.Value.DirectReportEmployeeIds;

        var items = await (
            from e in dbContext.Employees.AsNoTracking()
            where teamIds.Contains(e.Id)
            join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
            join j in dbContext.Jobs.AsNoTracking() on p.JobId equals j.Id
            join m in dbContext.Employees.AsNoTracking() on e.CurrentManagerId equals m.Id into managers
            from m in managers.DefaultIfEmpty()
            orderby e.Name.FirstName
            select new EmployeeDto(
                e.Id, e.EmployeeNumber, e.Name.FirstName, e.Name.LastName, e.Name.MiddleName,
                e.Name.MiddleName == null ? e.Name.FirstName + " " + e.Name.LastName : e.Name.FirstName + " " + e.Name.MiddleName + " " + e.Name.LastName,
                e.ArabicFullName, e.PreferredName, e.Gender.ToString(), e.DateOfBirth, e.Nationality, e.NationalId,
                e.PassportNumber, e.MaritalStatus, e.PhoneNumber, e.MobileNumber, e.PersonalEmail, e.WorkEmail,
                e.AddressLine, e.City, e.Country, e.HireDate, e.OriginalHireDate, e.EmployeeType.ToString(),
                e.EmploymentStatus.ToString(), e.CurrentPositionId, p.Code, j.Name, e.CurrentManagerId,
                m != null ? (m.Name.MiddleName == null ? m.Name.FirstName + " " + m.Name.LastName : m.Name.FirstName + " " + m.Name.MiddleName + " " + m.Name.LastName) : null,
                e.Fte, e.IsActive, e.RehireOfEmployeeId, e.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
