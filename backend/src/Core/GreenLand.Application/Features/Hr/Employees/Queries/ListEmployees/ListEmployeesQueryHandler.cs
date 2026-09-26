using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Employees.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Employees.Queries.ListEmployees;

/// <summary>Masks National ID/Passport Number/Bank Account Number/IBAN (spec §176/§124) unless the caller
/// holds <c>hr:employees:pii:read</c> -- see <c>GetEmployeeByIdQueryHandler</c> for why this is a separate
/// permission tier rather than folding into <c>hr:employees:read</c>.</summary>
public sealed class ListEmployeesQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<ListEmployeesQuery, Result<PagedResult<EmployeeDto>>>
{
    public async Task<Result<PagedResult<EmployeeDto>>> Handle(ListEmployeesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Employees.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(e => e.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(e =>
                e.EmployeeNumber.Contains(search) || e.Name.FirstName.Contains(search) || e.Name.LastName.Contains(search));
        }

        var joined =
            from e in query
            join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
            join j in dbContext.Jobs.AsNoTracking() on p.JobId equals j.Id
            join m in dbContext.Employees.AsNoTracking() on e.CurrentManagerId equals m.Id into managers
            from m in managers.DefaultIfEmpty()
            select new { e, p, j, m };

        if (request.FacilityId is not null)
            joined = joined.Where(x => x.p.FacilityId == request.FacilityId);

        if (request.OrgUnitId is not null)
            joined = joined.Where(x => x.p.OrgUnitId == request.OrgUnitId);

        joined = joined.OrderBy(x => x.e.Name.LastName).ThenBy(x => x.e.Name.FirstName).ThenBy(x => x.e.Id);

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new EmployeeDto(
                x.e.Id, x.e.EmployeeNumber, x.e.Name.FirstName, x.e.Name.LastName, x.e.Name.MiddleName,
                x.e.Name.MiddleName == null ? x.e.Name.FirstName + " " + x.e.Name.LastName : x.e.Name.FirstName + " " + x.e.Name.MiddleName + " " + x.e.Name.LastName,
                x.e.ArabicFullName, x.e.PreferredName, x.e.Gender.ToString(), x.e.DateOfBirth, x.e.Nationality, x.e.NationalId,
                x.e.PassportNumber, x.e.MaritalStatus, x.e.PhoneNumber, x.e.MobileNumber, x.e.PersonalEmail, x.e.WorkEmail,
                x.e.AddressLine, x.e.City, x.e.Country, x.e.HireDate, x.e.OriginalHireDate, x.e.EmployeeType.ToString(),
                x.e.EmploymentStatus.ToString(), x.e.CurrentPositionId, x.p.Code, x.j.Name, x.e.CurrentManagerId,
                x.m != null ? (x.m.Name.MiddleName == null ? x.m.Name.FirstName + " " + x.m.Name.LastName : x.m.Name.FirstName + " " + x.m.Name.MiddleName + " " + x.m.Name.LastName) : null,
                x.e.Fte, x.e.IsActive, x.e.RehireOfEmployeeId, x.e.CreatedAt, x.e.BankName, x.e.BankAccountNumber, x.e.Iban, x.e.AppUserId))
            .ToListAsync(cancellationToken);

        if (!currentUser.HasPermission(EmployeeDto.PiiPermissionCode))
            items = items.Select(d => d.WithPiiMasked()).ToList();

        return Result.Success(new PagedResult<EmployeeDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
