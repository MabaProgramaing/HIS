using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.JobFamilies.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.JobFamilies.Commands.CreateJobFamily;

public sealed class CreateJobFamilyCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreateJobFamilyCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateJobFamilyCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<JobFamily>();

        var code = request.Code.Trim().ToUpperInvariant();

        var existing = await repository.FirstOrDefaultAsync(new JobFamilyByCodeSpec(code), cancellationToken);

        if (existing is not null)
            return Result.Failure<Guid>(Error.Conflict("JobFamily.CodeTaken", $"Job family code '{code}' is already in use."));

        var jobFamily = JobFamily.Create(request.Code, request.Name, request.ArabicName);

        await repository.AddAsync(jobFamily, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(jobFamily.Id);
    }
}
