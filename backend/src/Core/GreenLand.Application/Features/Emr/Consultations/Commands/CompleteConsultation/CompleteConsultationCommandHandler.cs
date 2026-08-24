using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.Consultations.Commands.CompleteConsultation;

public sealed class CompleteConsultationCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CompleteConsultationCommand, Result>
{
    public async Task<Result> Handle(CompleteConsultationCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Consultation>();
        var consultation = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (consultation is null)
            return Result.Failure(Error.NotFound("Consultation.NotFound", $"Consultation '{request.Id}' was not found."));

        try
        {
            consultation.Complete(request.Response, request.Recommendations, request.FollowUpInstructions, dateTimeProvider.UtcNow);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Result.Failure(Error.Conflict("Consultation.InvalidStatus", ex.Message));
        }

        repository.Update(consultation);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
