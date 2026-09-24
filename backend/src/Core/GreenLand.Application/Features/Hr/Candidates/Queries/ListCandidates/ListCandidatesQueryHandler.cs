using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Candidates.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Candidates.Queries.ListCandidates;

public sealed class ListCandidatesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCandidatesQuery, Result<PagedResult<CandidateDto>>>
{
    public async Task<Result<PagedResult<CandidateDto>>> Handle(ListCandidatesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Candidates.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim().ToLower();
            query = query.Where(c =>
                c.Name.FirstName.ToLower().Contains(search) ||
                c.Name.LastName.ToLower().Contains(search) ||
                c.Email.ToLower().Contains(search) ||
                c.CandidateNumber.ToLower().Contains(search));
        }

        if (request.RecruitmentSource is not null)
            query = query.Where(c => c.RecruitmentSource == request.RecruitmentSource);

        if (request.IsActive is not null)
            query = query.Where(c => c.IsActive == request.IsActive);

        if (request.IsBlacklisted is not null)
            query = query.Where(c => c.IsBlacklisted == request.IsBlacklisted);

        var joined =
            from c in query
            join re in dbContext.Employees.AsNoTracking() on c.ReferredByEmployeeId equals re.Id into reGroup
            from re in reGroup.DefaultIfEmpty()
            orderby c.CreatedAt descending, c.Id
            select new { c, re };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new CandidateDto(
                x.c.Id, x.c.CandidateNumber, x.c.Name.FirstName, x.c.Name.LastName, x.c.Name.MiddleName, x.c.Name.FullName,
                x.c.Email, x.c.Phone, x.c.DateOfBirth, x.c.Gender == null ? null : x.c.Gender.ToString(), x.c.Nationality, x.c.NationalId,
                x.c.PassportNumber, x.c.CurrentEmployer, x.c.CurrentJobTitle, x.c.CurrentSalary, x.c.ExpectedSalary, x.c.NoticePeriodDays,
                x.c.AvailabilityDate, x.c.Specialty, x.c.SkillsSummary, x.c.LicensesSummary, x.c.CertificationsSummary,
                x.c.RecruitmentSource.ToString(), x.c.ReferredByEmployeeId, x.re == null ? null : x.re.Name.FirstName + " " + x.re.Name.LastName,
                x.c.Notes, x.c.IsBlacklisted, x.c.BlacklistReason, x.c.ConsentGivenAt, x.c.IsActive, x.c.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<CandidateDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
