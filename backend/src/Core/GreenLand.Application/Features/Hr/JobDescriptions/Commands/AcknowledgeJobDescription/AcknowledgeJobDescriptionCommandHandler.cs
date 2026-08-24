using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.JobDescriptions.Commands.AcknowledgeJobDescription;

public sealed class AcknowledgeJobDescriptionCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<AcknowledgeJobDescriptionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AcknowledgeJobDescriptionCommand request, CancellationToken cancellationToken)
    {
        var jobDescription = await dbContext.JobDescriptions.AsNoTracking().FirstOrDefaultAsync(d => d.Id == request.JobDescriptionId, cancellationToken);

        if (jobDescription is null)
            return Result.Failure<Guid>(Error.Validation("JobDescriptionAcknowledgement.InvalidJobDescription", "The specified job description does not exist."));

        var employeeExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.EmployeeId, cancellationToken);

        if (!employeeExists)
            return Result.Failure<Guid>(Error.Validation("JobDescriptionAcknowledgement.InvalidEmployee", "The specified employee does not exist."));

        var alreadyAcknowledged = await dbContext.JobDescriptionAcknowledgements.AsNoTracking()
            .AnyAsync(a => a.JobDescriptionId == request.JobDescriptionId && a.EmployeeId == request.EmployeeId, cancellationToken);

        if (alreadyAcknowledged)
            return Result.Failure<Guid>(Error.Conflict("JobDescriptionAcknowledgement.AlreadyAcknowledged", "This employee has already acknowledged this job description version."));

        var acknowledgement = JobDescriptionAcknowledgement.Create(request.JobDescriptionId, request.EmployeeId, request.SignedBy, dateTimeProvider.UtcNow);

        await unitOfWork.Repository<JobDescriptionAcknowledgement>().AddAsync(acknowledgement, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(acknowledgement.Id);
    }
}
