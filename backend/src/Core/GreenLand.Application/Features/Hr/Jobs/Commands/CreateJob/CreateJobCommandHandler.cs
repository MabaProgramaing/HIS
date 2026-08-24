using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Jobs.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Jobs.Commands.CreateJob;

public sealed class CreateJobCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateJobCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateJobCommand request, CancellationToken cancellationToken)
    {
        var jobFamilyExists = await dbContext.JobFamilies.AsNoTracking().AnyAsync(f => f.Id == request.JobFamilyId, cancellationToken);

        if (!jobFamilyExists)
            return Result.Failure<Guid>(Error.Validation("Job.InvalidJobFamily", "The specified job family does not exist."));

        if (request.JobGradeId is not null)
        {
            var jobGradeExists = await dbContext.JobGrades.AsNoTracking().AnyAsync(g => g.Id == request.JobGradeId, cancellationToken);

            if (!jobGradeExists)
                return Result.Failure<Guid>(Error.Validation("Job.InvalidJobGrade", "The specified job grade does not exist."));
        }

        var repository = unitOfWork.Repository<Job>();

        var code = request.Code.Trim().ToUpperInvariant();

        var existing = await repository.FirstOrDefaultAsync(new JobByCodeSpec(code), cancellationToken);

        if (existing is not null)
            return Result.Failure<Guid>(Error.Conflict("Job.CodeTaken", $"Job code '{code}' is already in use."));

        var job = Job.Create(
            request.Code,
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

        await repository.AddAsync(job, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(job.Id);
    }
}
