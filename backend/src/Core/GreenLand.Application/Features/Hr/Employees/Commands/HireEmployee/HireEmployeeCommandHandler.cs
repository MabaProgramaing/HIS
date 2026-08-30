using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Employees.Specifications;
using GreenLand.Application.Features.Hr.NumberingSequences;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Employees.Commands.HireEmployee;

/// <summary>A future-dated <see cref="HireEmployeeCommand.HireDate"/> lands the new employee on
/// <see cref="EmploymentStatus.PreHire"/> (P1 gap-analysis finding), not the ordinary
/// Active/<c>IsActive</c>-true default -- see <see cref="Employee.MarkAsPreHire"/>. A same-day-or-past
/// hire date is completely unaffected and keeps the original behavior exactly.</summary>
public sealed class HireEmployeeCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<HireEmployeeCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(HireEmployeeCommand request, CancellationToken cancellationToken)
    {
        var employeeRepository = unitOfWork.Repository<Employee>();

        // Position is resolved before the employee number so an auto-generated number can be scoped to the
        // hired position's facility (spec §129 "Numbering Sequences").
        var positionRepository = unitOfWork.Repository<Position>();
        var position = await positionRepository.GetByIdAsync(request.PositionId, cancellationToken);

        if (position is null)
            return Result.Failure<Guid>(Error.Validation("Employee.InvalidPosition", "The specified position does not exist."));

        if (position.Status is not PositionStatus.Vacant)
            return Result.Failure<Guid>(Error.Conflict("Employee.PositionNotVacant", "The specified position is not vacant."));

        string employeeNumber;

        if (string.IsNullOrWhiteSpace(request.EmployeeNumber))
        {
            var generated = await NumberingSequenceResolver.GenerateNumberAsync(
                unitOfWork, NumberingSequenceType.EmployeeNumber, position.FacilityId, "Employee", "employee number", cancellationToken);

            if (generated.IsFailure)
                return Result.Failure<Guid>(generated.FirstError);

            employeeNumber = generated.Value;
        }
        else
        {
            employeeNumber = request.EmployeeNumber.Trim();
        }

        // Normalized here (not just inside Employee.Create) so the uniqueness pre-check below compares
        // against exactly what will actually be persisted, for both an explicit and a generated number.
        employeeNumber = employeeNumber.ToUpperInvariant();

        var existingByNumber = await employeeRepository.FirstOrDefaultAsync(new EmployeeByNumberSpec(employeeNumber), cancellationToken);

        if (existingByNumber is not null)
            return Result.Failure<Guid>(Error.Conflict("Employee.NumberTaken", $"Employee number '{employeeNumber}' is already in use."));

        if (!string.IsNullOrWhiteSpace(request.NationalId))
        {
            var nationalIdTaken = await dbContext.Employees.AsNoTracking()
                .AnyAsync(e => e.NationalId == request.NationalId, cancellationToken);

            if (nationalIdTaken)
                return Result.Failure<Guid>(Error.Conflict("Employee.NationalIdTaken", "An employee with this national ID already exists."));
        }

        if (request.ManagerId is not null)
        {
            var managerExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.ManagerId, cancellationToken);

            if (!managerExists)
                return Result.Failure<Guid>(Error.Validation("Employee.InvalidManager", "The specified manager does not exist."));
        }

        var employee = Employee.Create(
            employeeNumber,
            PersonName.Create(request.FirstName, request.LastName, request.MiddleName),
            request.Gender,
            request.DateOfBirth,
            request.HireDate,
            request.EmployeeType,
            request.PositionId,
            request.Fte,
            request.ManagerId,
            request.ArabicFullName,
            request.PreferredName,
            request.Nationality,
            request.NationalId,
            request.PassportNumber,
            request.MaritalStatus,
            request.PhoneNumber,
            request.MobileNumber,
            request.PersonalEmail,
            request.WorkEmail,
            request.AddressLine,
            request.City,
            request.Country);

        if (request.HireDate > DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date))
            employee.MarkAsPreHire();

        await employeeRepository.AddAsync(employee, cancellationToken);

        position.MarkFilled();
        positionRepository.Update(position);

        var assignment = EmploymentAssignment.Open(
            employee.Id, request.PositionId, request.ManagerId, request.Fte, request.HireDate, "Hire");

        await unitOfWork.Repository<EmploymentAssignment>().AddAsync(assignment, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(employee.Id);
    }
}
