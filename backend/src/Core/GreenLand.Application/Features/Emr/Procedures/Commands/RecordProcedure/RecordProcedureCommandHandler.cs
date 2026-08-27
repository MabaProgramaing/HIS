using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Procedures.Commands.RecordProcedure;

public sealed class RecordProcedureCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<RecordProcedureCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordProcedureCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var patientExists = await dbContext.Patients.AsNoTracking().AnyAsync(p => p.Id == request.PatientId, cancellationToken);

        if (!patientExists)
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        // Structured procedure + indication (policy §12).
        var procedureName = request.ProcedureName;
        if (request.ProcedureDefinitionId is { } definitionId)
        {
            var name = await dbContext.ProcedureDefinitions.AsNoTracking()
                .Where(d => d.Id == definitionId && d.IsActive).Select(d => d.NameEn)
                .FirstOrDefaultAsync(cancellationToken);
            if (name is null)
                return Result.Failure<Guid>(Error.Validation("ProcedureRecord.InvalidProcedure", "The selected procedure is not an active catalog entry."));
            procedureName = name;
        }

        if (string.IsNullOrWhiteSpace(procedureName))
            return Result.Failure<Guid>(Error.Validation("ProcedureRecord.NameRequired", "Either a procedure reference or a procedure name is required."));

        var indication = request.Indication;
        if (request.IndicationDiagnosisId is { } diagnosisId)
        {
            var name = await dbContext.DiagnosisDefinitions.AsNoTracking()
                .Where(d => d.Id == diagnosisId && d.IsActive).Select(d => d.NameEn)
                .FirstOrDefaultAsync(cancellationToken);
            if (name is null)
                return Result.Failure<Guid>(Error.Validation("ProcedureRecord.InvalidDiagnosis", "The selected indication is not an active catalog entry."));
            indication ??= name;
        }

        var record = ProcedureRecord.Create(
            request.PatientId,
            procedureName,
            currentUser.UserId.Value,
            request.PerformedAt,
            request.EncounterId,
            request.ClinicalOrderId,
            request.ProcedureDefinitionId,
            request.IndicationDiagnosisId,
            indication,
            request.Location,
            request.Assistants,
            request.Findings,
            request.Complications,
            request.Outcome,
            request.MaterialsUsed,
            request.Notes);

        await unitOfWork.Repository<ProcedureRecord>().AddAsync(record, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(record.Id);
    }
}
