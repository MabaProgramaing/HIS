using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.Consultations.Commands.DeclineConsultation;

public sealed class DeclineConsultationCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<DeclineConsultationCommand, Result>
{
    public async Task<Result> Handle(DeclineConsultationCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Consultation>();
        var consultation = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (consultation is null)
            return Result.Failure(Error.NotFound("Consultation.NotFound", $"Consultation '{request.Id}' was not found."));

        try
        {
            consultation.Decline(request.Reason, request.ReasonItemId);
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
