using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.MedicalHistory.Commands.AddPastMedicalHistoryEntry;

public sealed class AddPastMedicalHistoryEntryCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<AddPastMedicalHistoryEntryCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddPastMedicalHistoryEntryCommand request, CancellationToken cancellationToken)
    {
        var patientExists = await dbContext.Patients.AsNoTracking()
            .AnyAsync(p => p.Id == request.PatientId, cancellationToken);

        if (!patientExists)
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        // Structured entry (policy §12): a catalog diagnosis resolves the terminology snapshot and
        // defaults the condition; manual code parts remain valid for legacy/uncataloged codes.
        ClinicalCode? code;
        var condition = request.Condition;
        if (request.DiagnosisDefinitionId is { } definitionId)
        {
            var resolved = await ClinicalReferenceResolver.ResolveDiagnosisCodeAsync(dbContext, definitionId, cancellationToken);
            if (resolved.IsFailure)
                return Result.Failure<Guid>(resolved.FirstError);
            code = resolved.Value;
            condition = string.IsNullOrWhiteSpace(condition) ? code.Display : condition;
        }
        else
        {
            code = string.IsNullOrWhiteSpace(request.CodeSystem)
                ? null
                : ClinicalCode.Create(request.CodeSystem, request.Code!, request.CodeDisplay!);
        }

        if (string.IsNullOrWhiteSpace(condition))
            return Result.Failure<Guid>(Error.Validation(
                "MedicalHistory.ConditionRequired", "Either a diagnosis reference or a condition is required."));

        var entry = PastMedicalHistoryEntry.Create(
            request.PatientId, condition, code, request.OnsetDate, request.Notes, request.DiagnosisDefinitionId);

        var repository = unitOfWork.Repository<PastMedicalHistoryEntry>();
        await repository.AddAsync(entry, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(entry.Id);
    }
}
