using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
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

        var code = string.IsNullOrWhiteSpace(request.CodeSystem)
            ? null
            : ClinicalCode.Create(request.CodeSystem, request.Code!, request.CodeDisplay!);

        var entry = PastMedicalHistoryEntry.Create(request.PatientId, request.Condition, code, request.OnsetDate, request.Notes);

        var repository = unitOfWork.Repository<PastMedicalHistoryEntry>();
        await repository.AddAsync(entry, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(entry.Id);
    }
}
