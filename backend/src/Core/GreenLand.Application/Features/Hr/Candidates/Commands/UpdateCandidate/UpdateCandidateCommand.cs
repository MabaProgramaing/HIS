using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Candidates.Commands.UpdateCandidate;

public sealed record UpdateCandidateCommand(
    Guid Id,
    string FirstName,
    string LastName,
    string? MiddleName,
    string Email,
    string? Phone,
    DateOnly? DateOfBirth,
    Gender? Gender,
    string? Nationality,
    string? NationalId,
    string? PassportNumber,
    string? CurrentEmployer,
    string? CurrentJobTitle,
    decimal? CurrentSalary,
    decimal? ExpectedSalary,
    int? NoticePeriodDays,
    DateOnly? AvailabilityDate,
    string? Specialty,
    string? SkillsSummary,
    string? LicensesSummary,
    string? CertificationsSummary,
    string? Notes) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:candidates:write";
}
