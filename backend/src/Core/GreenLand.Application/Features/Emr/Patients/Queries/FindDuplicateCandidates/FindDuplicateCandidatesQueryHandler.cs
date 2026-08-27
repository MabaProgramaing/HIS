using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Patients.Queries.FindDuplicateCandidates;

/// <summary>
/// Deterministic weighted matching: exact national-id/passport are near-certain, DOB+name and
/// phone contribute partial scores. Candidate pre-filter runs in SQL; scoring in memory.
/// </summary>
public sealed class FindDuplicateCandidatesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<FindDuplicateCandidatesQuery, Result<IReadOnlyList<DuplicateCandidateDto>>>
{
    public async Task<Result<IReadOnlyList<DuplicateCandidateDto>>> Handle(
        FindDuplicateCandidatesQuery request, CancellationToken cancellationToken)
    {
        string? nationalId = request.NationalId, passport = request.PassportNumber,
            firstName = request.FirstName, lastName = request.LastName, phone = request.PhoneNumber;
        DateOnly? dateOfBirth = request.DateOfBirth;
        var selfId = request.PatientId ?? Guid.Empty;

        if (request.PatientId is { } patientId)
        {
            var self = await dbContext.Patients.AsNoTracking()
                .Where(p => p.Id == patientId)
                .Select(p => new { p.NationalId, p.PassportNumber, p.Name.FirstName, p.Name.LastName, p.DateOfBirth, p.PhoneNumber })
                .FirstOrDefaultAsync(cancellationToken);

            if (self is null)
                return Result.Failure<IReadOnlyList<DuplicateCandidateDto>>(
                    Error.NotFound("Patient.NotFound", $"Patient '{patientId}' was not found."));

            nationalId = self.NationalId;
            passport = self.PassportNumber;
            firstName = self.FirstName;
            lastName = self.LastName;
            dateOfBirth = self.DateOfBirth;
            phone = self.PhoneNumber;
        }

        nationalId = Normalize(nationalId);
        passport = Normalize(passport);
        phone = Normalize(phone);
        var first = Normalize(firstName)?.ToLowerInvariant();
        var last = Normalize(lastName)?.ToLowerInvariant();

        if (nationalId is null && passport is null && phone is null && dateOfBirth is null && last is null)
            return Result.Success<IReadOnlyList<DuplicateCandidateDto>>([]);

        // SQL pre-filter: anything sharing one strong identifier or DOB or last name.
        var candidates = await dbContext.Patients.AsNoTracking()
            .Where(p => p.Id != selfId && (
                (nationalId != null && p.NationalId == nationalId) ||
                (passport != null && p.PassportNumber == passport) ||
                (phone != null && (p.PhoneNumber == phone || p.SecondaryPhoneNumber == phone)) ||
                (dateOfBirth != null && p.DateOfBirth == dateOfBirth) ||
                (last != null && p.Name.LastName.ToLower() == last)))
            .Select(p => new
            {
                p.Id, p.Mrn, p.Name.FirstName, p.Name.LastName, p.DateOfBirth,
                p.NationalId, p.PassportNumber, p.PhoneNumber, p.SecondaryPhoneNumber,
            })
            .Take(200)
            .ToListAsync(cancellationToken);

        var scored = new List<DuplicateCandidateDto>();

        foreach (var c in candidates)
        {
            var matched = new List<string>();
            decimal score = 0;

            if (nationalId is not null && string.Equals(c.NationalId, nationalId, StringComparison.OrdinalIgnoreCase))
            {
                score += 1.0m;
                matched.Add("NationalId");
            }

            if (passport is not null && string.Equals(c.PassportNumber, passport, StringComparison.OrdinalIgnoreCase))
            {
                score += 0.9m;
                matched.Add("Passport");
            }

            if (phone is not null && (c.PhoneNumber == phone || c.SecondaryPhoneNumber == phone))
            {
                score += 0.4m;
                matched.Add("Phone");
            }

            var sameLast = last is not null && c.LastName.ToLowerInvariant() == last;
            var sameFirst = first is not null && c.FirstName.ToLowerInvariant() == first;
            var sameDob = dateOfBirth is not null && c.DateOfBirth == dateOfBirth;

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
                scored.Add(new DuplicateCandidateDto(
                    c.Id, c.Mrn, $"{c.FirstName} {c.LastName}", c.DateOfBirth, c.NationalId, c.PhoneNumber,
                    Math.Min(score, 1.0m), matched));
        }

        return Result.Success<IReadOnlyList<DuplicateCandidateDto>>(
            scored.OrderByDescending(s => s.Score).Take(20).ToList());
    }

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
