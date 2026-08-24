using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Jobs.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Jobs.Queries.GetJobById;

public sealed class GetJobByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetJobByIdQuery, Result<JobDto>>
{
    public async Task<Result<JobDto>> Handle(GetJobByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from j in dbContext.Jobs.AsNoTracking()
            where j.Id == request.Id
            join f in dbContext.JobFamilies.AsNoTracking() on j.JobFamilyId equals f.Id
            join g in dbContext.JobGrades.AsNoTracking() on j.JobGradeId equals g.Id into grades
            from g in grades.DefaultIfEmpty()
            select new JobDto(
                j.Id, j.Code, j.Name, j.ArabicName, j.JobFamilyId, f.Name, j.JobGradeId, g != null ? g.Name : null,
                j.JobFunction, j.JobCategory, j.JobLevel, j.CareerLevel, j.Description, j.Responsibilities,
                j.RequiredQualifications, j.RequiredEducation, j.MinimumExperienceYears, j.RequiredSkills,
                j.WorkingConditions, j.PhysicalRequirements, j.RiskClassification.ToString(), j.IsActive, j.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<JobDto>(Error.NotFound("Job.NotFound", $"Job '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
