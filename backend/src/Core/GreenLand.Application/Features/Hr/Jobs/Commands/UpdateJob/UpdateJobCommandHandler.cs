using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Jobs.Commands.UpdateJob;

public sealed class UpdateJobCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<UpdateJobCommand, Result>
{
    public async Task<Result> Handle(UpdateJobCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Job>();

        var job = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (job is null)
            return Result.Failure(Error.NotFound("Job.NotFound", $"Job '{request.Id}' was not found."));

        var jobFamilyExists = await dbContext.JobFamilies.AsNoTracking().AnyAsync(f => f.Id == request.JobFamilyId, cancellationToken);

        if (!jobFamilyExists)
            return Result.Failure(Error.Validation("Job.InvalidJobFamily", "The specified job family does not exist."));

        if (request.JobGradeId is not null)
        {
            var jobGradeExists = await dbContext.JobGrades.AsNoTracking().AnyAsync(g => g.Id == request.JobGradeId, cancellationToken);

            if (!jobGradeExists)
                return Result.Failure(Error.Validation("Job.InvalidJobGrade", "The specified job grade does not exist."));
        }

        job.Update(
            request.Name,
            request.JobFamilyId,
            request.JobGradeId,
            request.ArabicName,
            request.JobFunction,
            request.JobCategory,
            request.JobLevel,
            request.CareerLevel,
            request.Description,
            request.Responsibilities,
            request.RequiredQualifications,
            request.RequiredEducation,
            request.MinimumExperienceYears,
            request.RequiredSkills,
            request.WorkingConditions,
            request.PhysicalRequirements,
            request.RiskClassification);

        repository.Update(job);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
