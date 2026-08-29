using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Employees.Queries.FindDuplicateEmployees;

/// <summary>
/// Deterministic weighted matching, mirroring <c>Emr.Patients.FindDuplicateCandidatesQueryHandler</c>:
/// exact national-id/passport/email are near-certain, DOB+name and phone contribute partial scores.
/// Candidate pre-filter runs in SQL; scoring in memory.
/// </summary>
public sealed class FindDuplicateEmployeesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<FindDuplicateEmployeesQuery, Result<IReadOnlyList<DuplicateEmployeeDto>>>
{
    public async Task<Result<IReadOnlyList<DuplicateEmployeeDto>>> Handle(
        FindDuplicateEmployeesQuery request, CancellationToken cancellationToken)
    {
        string? nationalId = request.NationalId, passport = request.PassportNumber,
            firstName = request.FirstName, lastName = request.LastName, phone = request.PhoneNumber, email = request.Email;
        DateOnly? dateOfBirth = request.DateOfBirth;
        var selfId = request.EmployeeId ?? Guid.Empty;

        if (request.EmployeeId is { } employeeId)
        {
            var self = await dbContext.Employees.AsNoTracking()
                .Where(e => e.Id == employeeId)
                .Select(e => new
                {
                    e.NationalId, e.PassportNumber, e.Name.FirstName, e.Name.LastName, e.DateOfBirth,
                    e.PhoneNumber, e.MobileNumber, e.PersonalEmail, e.WorkEmail,
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (self is null)
                return Result.Failure<IReadOnlyList<DuplicateEmployeeDto>>(
                    Error.NotFound("Employee.NotFound", $"Employee '{employeeId}' was not found."));

            nationalId = self.NationalId;
            passport = self.PassportNumber;
            firstName = self.FirstName;
            lastName = self.LastName;
            dateOfBirth = self.DateOfBirth;
            phone = self.PhoneNumber ?? self.MobileNumber;
            email = self.PersonalEmail ?? self.WorkEmail;
        }

        nationalId = Normalize(nationalId);
        passport = Normalize(passport);
        phone = Normalize(phone);
        email = Normalize(email)?.ToLowerInvariant();
        var first = Normalize(firstName)?.ToLowerInvariant();
        var last = Normalize(lastName)?.ToLowerInvariant();

        if (nationalId is null && passport is null && phone is null && email is null && dateOfBirth is null && last is null)
            return Result.Success<IReadOnlyList<DuplicateEmployeeDto>>([]);

        // SQL pre-filter: anything sharing one strong identifier or DOB or last name.
        var candidates = await dbContext.Employees.AsNoTracking()
            .Where(e => e.Id != selfId && (
                (nationalId != null && e.NationalId == nationalId) ||
                (passport != null && e.PassportNumber == passport) ||
                (email != null && (e.PersonalEmail == email || e.WorkEmail == email)) ||
                (phone != null && (e.PhoneNumber == phone || e.MobileNumber == phone)) ||
                (dateOfBirth != null && e.DateOfBirth == dateOfBirth) ||
                (last != null && e.Name.LastName.ToLower() == last)))
            .Select(e => new
            {
                e.Id, e.EmployeeNumber, e.Name.FirstName, e.Name.LastName, e.DateOfBirth,
                e.NationalId, e.PassportNumber, e.PhoneNumber, e.MobileNumber, e.PersonalEmail, e.WorkEmail,
            })
            .Take(200)
            .ToListAsync(cancellationToken);

        var scored = new List<DuplicateEmployeeDto>();

        foreach (var e in candidates)
        {
            var matched = new List<string>();
            decimal score = 0;

            if (nationalId is not null && string.Equals(e.NationalId, nationalId, StringComparison.OrdinalIgnoreCase))
            {
                score += 1.0m;
                matched.Add("NationalId");
            }

            if (passport is not null && string.Equals(e.PassportNumber, passport, StringComparison.OrdinalIgnoreCase))
            {
                score += 0.9m;
                matched.Add("Passport");
            }

            if (email is not null && (string.Equals(e.PersonalEmail, email, StringComparison.OrdinalIgnoreCase)
                                       || string.Equals(e.WorkEmail, email, StringComparison.OrdinalIgnoreCase)))
            {
                score += 0.7m;
                matched.Add("Email");
            }

            if (phone is not null && (e.PhoneNumber == phone || e.MobileNumber == phone))
            {
                score += 0.4m;
                matched.Add("Phone");
            }

            var sameLast = last is not null && e.LastName.ToLowerInvariant() == last;
            var sameFirst = first is not null && e.FirstName.ToLowerInvariant() == first;
            var sameDob = dateOfBirth is not null && e.DateOfBirth == dateOfBirth;

            if (sameDob && sameLast && sameFirst)
            {
                score += 0.8m;
                matched.Add("Name+DateOfBirth");
            }
            else if (sameDob && sameLast)
            {
                score += 0.5m;
                matched.Add("LastName+DateOfBirth");
            }
            else if (sameLast && sameFirst)
            {
                score += 0.3m;
                matched.Add("FullName");
            }
            else if (sameDob)
            {
                score += 0.1m;
                matched.Add("DateOfBirth");
            }

            if (score >= 0.4m)
                scored.Add(new DuplicateEmployeeDto(
                    e.Id, e.EmployeeNumber, $"{e.FirstName} {e.LastName}", e.DateOfBirth, e.NationalId,
                    e.PhoneNumber ?? e.MobileNumber, Math.Min(score, 1.0m), matched));
        }

        return Result.Success<IReadOnlyList<DuplicateEmployeeDto>>(
            scored.OrderByDescending(s => s.Score).Take(20).ToList());
    }

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
