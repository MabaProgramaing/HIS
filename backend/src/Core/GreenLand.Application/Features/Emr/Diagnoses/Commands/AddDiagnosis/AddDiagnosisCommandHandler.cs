using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Diagnoses.Commands.AddDiagnosis;

public sealed class AddDiagnosisCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<AddDiagnosisCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddDiagnosisCommand request, CancellationToken cancellationToken)
    {
        var encounter = await dbContext.Encounters.AsNoTracking()
            .Where(e => e.Id == request.EncounterId)
            .Select(e => new { e.PatientId })
            .FirstOrDefaultAsync(cancellationToken);

        if (encounter is null)
            return Result.Failure<Guid>(Error.NotFound("Encounter.NotFound", $"Encounter '{request.EncounterId}' was not found."));

        if (encounter.PatientId != request.PatientId)
            return Result.Failure<Guid>(Error.Validation("Diagnosis.EncounterPatientMismatch", "The specified encounter does not belong to this patient."));

        if (request.ProblemId is not null)
        {
            var problemExists = await dbContext.Problems.AsNoTracking()
                .AnyAsync(p => p.Id == request.ProblemId && p.PatientId == request.PatientId, cancellationToken);

            if (!problemExists)
                return Result.Failure<Guid>(Error.Validation("Diagnosis.InvalidProblem", "The specified problem does not exist for this patient."));
        }

        var diagnosis = Diagnosis.Create(
            request.PatientId,
            request.EncounterId,
            ClinicalCode.Create(request.CodeSystem, request.Code, request.CodeDisplay),
            request.ClinicalText,
            request.DiagnosisType,
            dateTimeProvider.UtcNow,
            request.ProblemId,
            request.ProviderId);

        var repository = unitOfWork.Repository<Diagnosis>();
        await repository.AddAsync(diagnosis, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(diagnosis.Id);
    }
}
