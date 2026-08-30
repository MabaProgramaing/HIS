using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Employees.Specifications;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Employees.Commands.RehireEmployee;

/// <summary>
/// Does not compose <c>HireEmployeeCommandHandler</c> -- <c>HireEmployeeCommand</c> is a public,
/// client-bound record; giving it a settable <c>RehireOfEmployeeId</c> would let any ordinary Hire caller
/// self-link an arbitrary previous employee, the exact class of "never trust a client-supplied id for a
/// sensitive link" bug the ESS/MSS security discipline (Phase 13) exists to prevent. Instead this handler
/// replicates <c>HireEmployeeCommandHandler</c>'s own checks directly and calls <see cref="Employee.Create"/>
/// with the <c>rehireOfEmployeeId</c> parameter only this internal path can ever set.
///
/// Eligibility (spec §186's "rehire eligibility") is read from the previous employee's most recent
/// <see cref="OffboardingCase"/> -- <see cref="OffboardingCase.RehireEligible"/>, set by HR at closure.
/// No closed case, or an explicit <c>false</c>, refuses the rehire unless <see cref="RehireEmployeeCommand.OverrideIneligibility"/>
/// is set (a simple HR override, not a second approval workflow -- spec leaves the exact governance to the
/// caller, and this build has no maker-checker engine yet to hang a second approval off of).
///
/// <see cref="Employee.OriginalHireDate"/> deliberately does NOT carry forward from the previous stint --
/// see <see cref="Employee.RehireOfEmployeeId"/>'s own doc-comment for why. The gap between the previous
/// stint's <see cref="OffboardingCase.LastWorkingDate"/> and this stint's <see cref="Employee.HireDate"/> is
/// recorded as a real <see cref="ServiceBreak"/> (spec §187), flagged against all four downstream
/// calculations by default -- the conservative real default for "the person was not employed here at all"
/// (HR can record a different kind of break, with different flags, via <c>CreateServiceBreakCommand</c>).
/// </summary>
public sealed class RehireEmployeeCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<RehireEmployeeCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RehireEmployeeCommand request, CancellationToken cancellationToken)
    {
        var previousEmployee = await unitOfWork.Repository<Employee>().GetByIdAsync(request.PreviousEmployeeId, cancellationToken);

        if (previousEmployee is null)
            return Result.Failure<Guid>(Error.Validation("Employee.NotFound", $"Employee '{request.PreviousEmployeeId}' was not found."));

        // Retired is a real, common rehire scenario (a retiree returning part-time/as a consultant) --
        // the actual eligibility gate is OffboardingCase.RehireEligible below, set explicitly by HR at
        // closure, so admitting Retired here doesn't weaken that gate. Deceased is excluded on purpose:
        // unlike every other status, that one is never a rehire candidate, full stop.
        if (previousEmployee.EmploymentStatus is not (EmploymentStatus.Terminated or EmploymentStatus.Retired))
            return Result.Failure<Guid>(Error.Conflict("Rehire.NotTerminated", "The previous employee record has not left the organization."));

        var lastCase = await dbContext.OffboardingCases.AsNoTracking()
            .Where(c => c.EmployeeId == request.PreviousEmployeeId && c.Status == OffboardingCaseStatus.Closed)
            .OrderByDescending(c => c.ClosedAt)
            .Select(c => new { c.RehireEligible, c.LastWorkingDate })
            .FirstOrDefaultAsync(cancellationToken);

        if (!request.OverrideIneligibility && lastCase?.RehireEligible != true)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "Rehire.NotEligible", "The previous employment record is not marked rehire-eligible. Override explicitly if this is intentional."));
        }

        var employeeRepository = unitOfWork.Repository<Employee>();
        var employeeNumber = request.EmployeeNumber.Trim().ToUpperInvariant();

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

        var positionRepository = unitOfWork.Repository<Position>();
        var position = await positionRepository.GetByIdAsync(request.PositionId, cancellationToken);

        if (position is null)
            return Result.Failure<Guid>(Error.Validation("Employee.InvalidPosition", "The specified position does not exist."));

        if (position.Status is not PositionStatus.Vacant)
            return Result.Failure<Guid>(Error.Conflict("Employee.PositionNotVacant", "The specified position is not vacant."));

        if (request.ManagerId is not null)
        {
            var managerExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.ManagerId, cancellationToken);

            if (!managerExists)
                return Result.Failure<Guid>(Error.Validation("Employee.InvalidManager", "The specified manager does not exist."));
        }

        var employee = Employee.Create(
            request.EmployeeNumber,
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
            request.Country,
            rehireOfEmployeeId: previousEmployee.Id);

        await employeeRepository.AddAsync(employee, cancellationToken);

        position.MarkFilled();
        positionRepository.Update(position);

        var assignment = EmploymentAssignment.Open(
            employee.Id, request.PositionId, request.ManagerId, request.Fte, request.HireDate, "Rehire");

        await unitOfWork.Repository<EmploymentAssignment>().AddAsync(assignment, cancellationToken);

        if (lastCase is not null && lastCase.LastWorkingDate < request.HireDate)
        {
            var serviceBreak = ServiceBreak.Create(
                employee.Id, lastCase.LastWorkingDate, request.HireDate, "Rehire gap",
                countsAgainstSeniority: true, countsAgainstLeave: true, countsAgainstBenefits: true, countsAgainstEndOfService: true,
                notes: $"Auto-recorded: gap between the previous stint's last working date and this rehire (previous employee {previousEmployee.Id}).");

            await unitOfWork.Repository<ServiceBreak>().AddAsync(serviceBreak, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(employee.Id);
    }
}
