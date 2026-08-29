using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Offboarding.Commands.CreateOffboardingCase;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.ResignationRequests.Commands.ProcessResignationRequest;

public sealed class ProcessResignationRequestCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ProcessResignationRequestCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ProcessResignationRequestCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ResignationRequest>();
        var resignationRequest = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (resignationRequest is null)
            return Result.Failure<Guid>(Error.NotFound("ResignationRequest.NotFound", $"Resignation request '{request.Id}' was not found."));

        if (resignationRequest.Status != ResignationRequestStatus.Acknowledged)
            return Result.Failure<Guid>(Error.Conflict("ResignationRequest.NotAcknowledged", "Only an acknowledged resignation request can be processed."));

        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);

        var offboardingCommand = new CreateOffboardingCaseCommand(
            resignationRequest.EmployeeId, TerminationReason.Resignation, today, resignationRequest.RequestedLastWorkingDate, "Resignation Request");

        var offboardingResult = await new CreateOffboardingCaseCommandHandler(unitOfWork, dbContext).Handle(offboardingCommand, cancellationToken);

        if (offboardingResult.IsFailure)
            return offboardingResult;

        resignationRequest.MarkProcessed(offboardingResult.Value);
        repository.Update(resignationRequest);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(offboardingResult.Value);
    }
}
