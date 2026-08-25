using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Commands.AddExposureFollowUpTest;

/// <summary>
/// <see cref="ExposureFollowUpTest.Create"/> has no knowledge of its parent incident's
/// <see cref="ExposureIncident.Status"/> -- this handler loads the incident and prechecks it is still
/// UnderManagement before adding a follow-up test, mirroring <c>AddPipObjectiveCommandHandler</c>.
/// </summary>
public sealed class AddExposureFollowUpTestCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<AddExposureFollowUpTestCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddExposureFollowUpTestCommand request, CancellationToken cancellationToken)
    {
        var incident = await unitOfWork.Repository<ExposureIncident>().GetByIdAsync(request.ExposureIncidentId, cancellationToken);

        if (incident is null)
            return Result.Failure<Guid>(Error.NotFound("ExposureIncident.NotFound", $"Exposure incident '{request.ExposureIncidentId}' was not found."));

        if (incident.Status != ExposureIncidentStatus.UnderManagement)
            return Result.Failure<Guid>(Error.Conflict("ExposureIncident.NotUnderManagement", "Cannot add a follow-up test to an incident that is not under management."));

        var test = ExposureFollowUpTest.Create(request.ExposureIncidentId, request.TestType, request.TestDate, request.Notes, dateTimeProvider.UtcNow);

        await unitOfWork.Repository<ExposureFollowUpTest>().AddAsync(test, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(test.Id);
    }
}
