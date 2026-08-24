using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Commands.RecordExposureFollowUpTestResult;

public sealed class RecordExposureFollowUpTestResultCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<RecordExposureFollowUpTestResultCommand, Result>
{
    public async Task<Result> Handle(RecordExposureFollowUpTestResultCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ExposureFollowUpTest>();
        var test = await repository.GetByIdAsync(request.TestId, cancellationToken);

        if (test is null)
            return Result.Failure(Error.NotFound("ExposureFollowUpTest.NotFound", $"Follow-up test '{request.TestId}' was not found."));

        if (test.Result is not null)
            return Result.Failure(Error.Conflict("ExposureFollowUpTest.AlreadyRecorded", "A result has already been recorded for this test."));

        test.RecordResult(request.Result);
        repository.Update(test);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
