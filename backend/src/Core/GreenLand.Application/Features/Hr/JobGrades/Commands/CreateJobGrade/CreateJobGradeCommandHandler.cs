using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.JobGrades.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.JobGrades.Commands.CreateJobGrade;

public sealed class CreateJobGradeCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreateJobGradeCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateJobGradeCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<JobGrade>();

        var code = request.Code.Trim().ToUpperInvariant();

        var existing = await repository.FirstOrDefaultAsync(new JobGradeByCodeSpec(code), cancellationToken);

        if (existing is not null)
            return Result.Failure<Guid>(Error.Conflict("JobGrade.CodeTaken", $"Job grade code '{code}' is already in use."));

        var jobGrade = JobGrade.Create(request.Code, request.Name, request.Level, request.ArabicName);

        await repository.AddAsync(jobGrade, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(jobGrade.Id);
    }
}
