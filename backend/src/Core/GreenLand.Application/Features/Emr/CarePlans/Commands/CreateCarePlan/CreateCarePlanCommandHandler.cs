using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.CarePlans.Commands.CreateCarePlan;

public sealed class CreateCarePlanCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<CreateCarePlanCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateCarePlanCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var patientExists = await dbContext.Patients.AsNoTracking().AnyAsync(p => p.Id == request.PatientId, cancellationToken);

        if (!patientExists)
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        CarePlan carePlan;

        try
        {
            carePlan = CarePlan.Create(
                request.PatientId,
                request.ProblemDescription,
                request.Goal,
                request.Intervention,
                currentUser.UserId.Value,
                request.EncounterId,
                request.Target,
                request.ResponsiblePersonId,
                request.ResponsibleTeam,
                request.PlannedDate,
                request.ReviewDate,
                request.ResponsibleTeamItemId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("CarePlan.InvalidRequest", ex.Message));
        }

        if (!string.IsNullOrWhiteSpace(request.OutcomeInstrumentCode))
        {
            var target = CarePlanOutcomeTarget.Apply(carePlan, request.OutcomeInstrumentCode, request.OutcomeTargetScore, request.OutcomeTargetDate);
            if (target.IsFailure)
                return Result.Failure<Guid>(target.FirstError);
        }

        var repository = unitOfWork.Repository<CarePlan>();
        await repository.AddAsync(carePlan, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(carePlan.Id);
    }
}
