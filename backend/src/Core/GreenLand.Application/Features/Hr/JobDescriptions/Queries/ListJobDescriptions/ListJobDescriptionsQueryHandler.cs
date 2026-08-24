using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.JobDescriptions.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.JobDescriptions.Queries.ListJobDescriptions;

public sealed class ListJobDescriptionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListJobDescriptionsQuery, Result<List<JobDescriptionDto>>>
{
    public async Task<Result<List<JobDescriptionDto>>> Handle(ListJobDescriptionsQuery request, CancellationToken cancellationToken)
    {
        var items = await (
            from d in dbContext.JobDescriptions.AsNoTracking()
            where d.JobId == request.JobId
            join j in dbContext.Jobs.AsNoTracking() on d.JobId equals j.Id
            orderby d.Version descending
            select new JobDescriptionDto(
                d.Id, d.JobId, j.Name, d.Version, d.SupersedesJobDescriptionId, d.Purpose, d.Duties, d.Responsibilities, d.Authorities,
                d.ReportingRelationships, d.RequiredEducation, d.RequiredExperience, d.RequiredSkills, d.RequiredCertifications,
                d.RequiredLicenses, d.RequiredCompetencies, d.Kpis, d.PhysicalRequirements, d.WorkingConditions, d.RiskExposure,
                d.Status.ToString(), d.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
