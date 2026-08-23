using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Problems.Commands.AddProblem;

public sealed class AddProblemCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<AddProblemCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddProblemCommand request, CancellationToken cancellationToken)
    {
        var patientExists = await dbContext.Patients.AsNoTracking()
            .AnyAsync(p => p.Id == request.PatientId, cancellationToken);

        if (!patientExists)
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        if (request.EncounterId is not null)
        {
            var encounterExists = await dbContext.Encounters.AsNoTracking()
                .AnyAsync(e => e.Id == request.EncounterId && e.PatientId == request.PatientId, cancellationToken);

            if (!encounterExists)
                return Result.Failure<Guid>(Error.Validation("Problem.InvalidEncounter", "The specified encounter does not exist for this patient."));
        }

        var code = string.IsNullOrWhiteSpace(request.CodeSystem)
            ? null
            : ClinicalCode.Create(request.CodeSystem, request.Code!, request.CodeDisplay!);

        var problem = Problem.Create(
            request.PatientId,
            request.Description,
            request.Chronicity,
            request.Certainty,
            request.EncounterId,
            code,
            request.OnsetDate,
            request.Notes);

        var repository = unitOfWork.Repository<Problem>();
        await repository.AddAsync(problem, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(problem.Id);
    }
}
