using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Candidates.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Candidates.Queries.GetCandidateById;

public sealed class GetCandidateByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetCandidateByIdQuery, Result<CandidateDetailDto>>
{
    public async Task<Result<CandidateDetailDto>> Handle(GetCandidateByIdQuery request, CancellationToken cancellationToken)
    {
        var candidateDto = await (
            from c in dbContext.Candidates.AsNoTracking()
            where c.Id == request.Id
            join re in dbContext.Employees.AsNoTracking() on c.ReferredByEmployeeId equals re.Id into reGroup
            from re in reGroup.DefaultIfEmpty()
            select new CandidateDto(
                c.Id, c.CandidateNumber, c.Name.FirstName, c.Name.LastName, c.Name.MiddleName, c.Name.FullName,
                c.Email, c.Phone, c.DateOfBirth, c.Gender == null ? null : c.Gender.ToString(), c.Nationality, c.NationalId,
                c.PassportNumber, c.CurrentEmployer, c.CurrentJobTitle, c.CurrentSalary, c.ExpectedSalary, c.NoticePeriodDays,
                c.AvailabilityDate, c.Specialty, c.SkillsSummary, c.LicensesSummary, c.CertificationsSummary,
                c.RecruitmentSource.ToString(), c.ReferredByEmployeeId, re == null ? null : re.Name.FirstName + " " + re.Name.LastName,
                c.Notes, c.IsBlacklisted, c.BlacklistReason, c.ConsentGivenAt, c.IsActive, c.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        if (candidateDto is null)
            return Result.Failure<CandidateDetailDto>(Error.NotFound("Candidate.NotFound", $"Candidate '{request.Id}' was not found."));

        var education = await dbContext.CandidateEducations.AsNoTracking()
            .Where(e => e.CandidateId == request.Id)
            .OrderByDescending(e => e.EndYear)
            .Select(e => new CandidateEducationDto(e.Id, e.CandidateId, e.Institution, e.Degree, e.FieldOfStudy, e.StartYear, e.EndYear, e.GradeOrGpa))
            .ToListAsync(cancellationToken);

        var employmentHistory = await dbContext.CandidateEmploymentHistories.AsNoTracking()
            .Where(h => h.CandidateId == request.Id)
            .OrderByDescending(h => h.StartDate)
            .Select(h => new CandidateEmploymentHistoryDto(h.Id, h.CandidateId, h.EmployerName, h.JobTitle, h.StartDate, h.EndDate, h.IsCurrent, h.Responsibilities))
            .ToListAsync(cancellationToken);

        var documents = await dbContext.CandidateDocuments.AsNoTracking()
            .Where(d => d.CandidateId == request.Id)
            .OrderByDescending(d => d.CreatedAt)
            .Select(d => new CandidateDocumentDto(d.Id, d.CandidateId, d.DocumentType.ToString(), d.FileName, d.ContentType, d.FileSizeBytes, d.Sha256Hash, d.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new CandidateDetailDto(candidateDto, education, employmentHistory, documents));
    }
}
