using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.JobDescriptions.Commands.CreateJobDescription;

public sealed class CreateJobDescriptionCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateJobDescriptionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateJobDescriptionCommand request, CancellationToken cancellationToken)
    {
        var jobExists = await dbContext.Jobs.AsNoTracking().AnyAsync(j => j.Id == request.JobId, cancellationToken);

        if (!jobExists)
            return Result.Failure<Guid>(Error.Validation("JobDescription.InvalidJob", "The specified job does not exist."));

        var existingVersions = await dbContext.JobDescriptions.AsNoTracking()
            .Where(d => d.JobId == request.JobId)
            .ToListAsync(cancellationToken);

        var currentActive = existingVersions.FirstOrDefault(d => d.Status == JobDescriptionStatus.Active);
        var nextVersion = existingVersions.Count == 0 ? 1 : existingVersions.Max(d => d.Version) + 1;

        var jobDescription = JobDescription.Create(
            request.JobId, request.Purpose, request.Duties, request.Responsibilities, request.Authorities, request.ReportingRelationships,
            request.RequiredEducation, request.RequiredExperience, request.RequiredSkills, request.RequiredCertifications,
            request.RequiredLicenses, request.RequiredCompetencies, request.Kpis, request.PhysicalRequirements,
            request.WorkingConditions, request.RiskExposure, nextVersion, currentActive?.Id);

        await unitOfWork.Repository<JobDescription>().AddAsync(jobDescription, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(jobDescription.Id);
    }
}
