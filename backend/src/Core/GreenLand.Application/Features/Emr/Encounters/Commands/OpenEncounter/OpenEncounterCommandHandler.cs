using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Encounters.Commands.OpenEncounter;

public sealed class OpenEncounterCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<OpenEncounterCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(OpenEncounterCommand request, CancellationToken cancellationToken)
    {
        var patientExists = await dbContext.Patients.AsNoTracking()
            .AnyAsync(p => p.Id == request.PatientId, cancellationToken);

        if (!patientExists)
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        var encounter = Encounter.Create(
            request.PatientId,
            request.EncounterType,
            request.Reason,
            request.Facility,
            dateTimeProvider.UtcNow,
            request.ChiefComplaint,
            request.Department,
            request.ProviderId,
            request.Location);

        var repository = unitOfWork.Repository<Encounter>();
        await repository.AddAsync(encounter, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(encounter.Id);
    }
}
