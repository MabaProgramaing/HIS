using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.JobDescriptions.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.JobDescriptions.Queries.GetJobDescriptionById;

public sealed class GetJobDescriptionByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetJobDescriptionByIdQuery, Result<JobDescriptionDto>>
{
    public async Task<Result<JobDescriptionDto>> Handle(GetJobDescriptionByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from d in dbContext.JobDescriptions.AsNoTracking()
            where d.Id == request.Id
            join j in dbContext.Jobs.AsNoTracking() on d.JobId equals j.Id
            select new JobDescriptionDto(
                d.Id, d.JobId, j.Name, d.Version, d.SupersedesJobDescriptionId, d.Purpose, d.Duties, d.Responsibilities, d.Authorities,
                d.ReportingRelationships, d.RequiredEducation, d.RequiredExperience, d.RequiredSkills, d.RequiredCertifications,
                d.RequiredLicenses, d.RequiredCompetencies, d.Kpis, d.PhysicalRequirements, d.WorkingConditions, d.RiskExposure,
                d.Status.ToString(), d.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<JobDescriptionDto>(Error.NotFound("JobDescription.NotFound", $"Job description '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
