using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Employees.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Employees.Queries.GetEmployeeById;

public sealed class GetEmployeeByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetEmployeeByIdQuery, Result<EmployeeDto>>
{
    public async Task<Result<EmployeeDto>> Handle(GetEmployeeByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from e in dbContext.Employees.AsNoTracking()
            where e.Id == request.Id
            join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
            join j in dbContext.Jobs.AsNoTracking() on p.JobId equals j.Id
            join m in dbContext.Employees.AsNoTracking() on e.CurrentManagerId equals m.Id into managers
            from m in managers.DefaultIfEmpty()
            select new EmployeeDto(
                e.Id, e.EmployeeNumber, e.Name.FirstName, e.Name.LastName, e.Name.MiddleName,
                e.Name.MiddleName == null ? e.Name.FirstName + " " + e.Name.LastName : e.Name.FirstName + " " + e.Name.MiddleName + " " + e.Name.LastName,
                e.ArabicFullName, e.PreferredName, e.Gender.ToString(), e.DateOfBirth, e.Nationality, e.NationalId,
                e.PassportNumber, e.MaritalStatus, e.PhoneNumber, e.MobileNumber, e.PersonalEmail, e.WorkEmail,
                e.AddressLine, e.City, e.Country, e.HireDate, e.OriginalHireDate, e.EmployeeType.ToString(),
                e.EmploymentStatus.ToString(), e.CurrentPositionId, p.Code, j.Name, e.CurrentManagerId,
                m != null ? (m.Name.MiddleName == null ? m.Name.FirstName + " " + m.Name.LastName : m.Name.FirstName + " " + m.Name.MiddleName + " " + m.Name.LastName) : null,
                e.Fte, e.IsActive, e.RehireOfEmployeeId, e.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<EmployeeDto>(Error.NotFound("Employee.NotFound", $"Employee '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
