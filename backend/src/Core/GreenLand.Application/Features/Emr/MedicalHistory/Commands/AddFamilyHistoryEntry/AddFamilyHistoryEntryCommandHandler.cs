using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.MedicalHistory.Commands.AddFamilyHistoryEntry;

public sealed class AddFamilyHistoryEntryCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<AddFamilyHistoryEntryCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddFamilyHistoryEntryCommand request, CancellationToken cancellationToken)
    {
        var patientExists = await dbContext.Patients.AsNoTracking()
            .AnyAsync(p => p.Id == request.PatientId, cancellationToken);

        if (!patientExists)
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        var code = string.IsNullOrWhiteSpace(request.CodeSystem)
            ? null
            : ClinicalCode.Create(request.CodeSystem, request.Code!, request.CodeDisplay!);

        var entry = FamilyHistoryEntry.Create(request.PatientId, request.Relationship, request.Condition, code, request.AgeOfOnset, request.Notes);

        var repository = unitOfWork.Repository<FamilyHistoryEntry>();
        await repository.AddAsync(entry, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(entry.Id);
    }
}
