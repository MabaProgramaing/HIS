using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.AnatomicalFindings.Commands.LinkAnatomicalFindingDiagnosis;

public sealed class LinkAnatomicalFindingDiagnosisCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<LinkAnatomicalFindingDiagnosisCommand, Result>
{
    public async Task<Result> Handle(LinkAnatomicalFindingDiagnosisCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<AnatomicalFinding>();

        var finding = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (finding is null)
            return Result.Failure(Error.NotFound("AnatomicalFinding.NotFound", $"Anatomical finding '{request.Id}' was not found."));

        foreach (var diagnosisId in new[] { request.SuspectedDiagnosisId, request.ConfirmedDiagnosisId })
        {
            if (diagnosisId is null)
                continue;

            var diagnosisExists = await dbContext.Diagnoses.AsNoTracking()
                .AnyAsync(d => d.Id == diagnosisId && d.PatientId == finding.PatientId, cancellationToken);

            if (!diagnosisExists)
                return Result.Failure(Error.Validation("AnatomicalFinding.InvalidDiagnosis", "The specified diagnosis does not exist for this patient."));
        }

        finding.LinkDiagnoses(request.SuspectedDiagnosisId, request.ConfirmedDiagnosisId);

        repository.Update(finding);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
