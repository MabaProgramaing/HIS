using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PreEmployment.Commands.RecordPreEmploymentCheckResult;

public sealed class RecordPreEmploymentCheckResultCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordPreEmploymentCheckResultCommand, Result>
{
    public async Task<Result> Handle(RecordPreEmploymentCheckResultCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PreEmploymentCheck>();

        var check = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (check is null)
            return Result.Failure(Error.NotFound("PreEmploymentCheck.NotFound", $"Pre-employment check '{request.Id}' was not found."));

        if (request.VerifiedByEmployeeId is not null)
        {
            var verifierExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.VerifiedByEmployeeId, cancellationToken);

            if (!verifierExists)
                return Result.Failure(Error.Validation("PreEmploymentCheck.InvalidVerifier", "The specified verifier does not exist."));
        }

        check.RecordResult(request.Status, request.VerifiedByEmployeeId, dateTimeProvider.UtcNow, request.Notes);

        repository.Update(check);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
