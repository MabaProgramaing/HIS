using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Adt.Commands.AdmitPatient;

public sealed class AdmitPatientCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<AdmitPatientCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AdmitPatientCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var patientExists = await dbContext.Patients.AsNoTracking().AnyAsync(p => p.Id == request.PatientId, cancellationToken);

        if (!patientExists)
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        var hasActiveAdmission = await dbContext.Admissions.AsNoTracking()
            .AnyAsync(a => a.PatientId == request.PatientId && a.Status == AdmissionStatus.Active, cancellationToken);

        if (hasActiveAdmission)
            return Result.Failure<Guid>(Error.Conflict("Admission.AlreadyAdmitted", "This patient already has an active admission."));

        if (request.EncounterId is not null)
        {
            var encounterExists = await dbContext.Encounters.AsNoTracking()
                .AnyAsync(e => e.Id == request.EncounterId && e.PatientId == request.PatientId, cancellationToken);

            if (!encounterExists)
                return Result.Failure<Guid>(Error.Validation("Admission.InvalidEncounter", "The specified encounter does not exist for this patient."));
        }

        // Structured admitting diagnosis (policy §12).
        var diagnosisText = request.AdmittingDiagnosisText;
        if (request.AdmittingDiagnosisId is { } diagnosisId)
        {
            var name = await dbContext.DiagnosisDefinitions.AsNoTracking()
                .Where(d => d.Id == diagnosisId && d.IsActive).Select(d => d.NameEn)
                .FirstOrDefaultAsync(cancellationToken);
            if (name is null)
                return Result.Failure<Guid>(Error.Validation("Admission.InvalidDiagnosis", "The selected diagnosis is not an active catalog entry."));
            diagnosisText = name;
        }

        var bedRepository = unitOfWork.Repository<Bed>();
        var bed = await bedRepository.GetByIdAsync(request.BedId, cancellationToken);

        if (bed is null || !bed.IsActive)
            return Result.Failure<Guid>(Error.Validation("Admission.InvalidBed", "The specified bed does not exist or is inactive."));

        if (bed.Status != BedStatus.Available)
            return Result.Failure<Guid>(Error.Conflict("Admission.BedUnavailable", $"Bed '{bed.Code}' is {bed.Status}."));

        var room = await dbContext.Rooms.AsNoTracking().FirstOrDefaultAsync(r => r.Id == bed.RoomId, cancellationToken);

        if (room is null)
            return Result.Failure<Guid>(Error.Validation("Admission.InvalidBed", "The bed's room could not be resolved."));

        var admission = Admission.Create(
            request.PatientId,
            request.AdmissionType,
            request.Source,
            currentUser.UserId.Value,
            room.WardId,
            room.Id,
            bed.Id,
            dateTimeProvider.UtcNow,
            request.EncounterId,
            request.AdmittingDiagnosisId,
            diagnosisText,
            request.PlannedDischargeAt);

        bed.Occupy();
        bedRepository.Update(bed);

        await unitOfWork.Repository<Admission>().AddAsync(admission, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(admission.Id);
    }
}
