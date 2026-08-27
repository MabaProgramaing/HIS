using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Patients.DTOs;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Patients.Queries.GetPatientById;

/// <summary>
/// The one place a patient's chart is "opened" (the frontend's patient-chart page fetches this
/// once on load) -- writes the spec §86 "Patient chart viewed"/"Sensitive chart accessed" audit
/// event here, the first query handler in this codebase to call IAuditService (every prior caller
/// was a command handler). See PHASE_19_SECURITY_HARDENING_BLUEPRINT.md.
/// </summary>
public sealed class GetPatientByIdQueryHandler(IApplicationDbContext dbContext, IAuditService auditService, ICurrentUserService currentUser)
    : IRequestHandler<GetPatientByIdQuery, Result<PatientDto>>
{
    public async Task<Result<PatientDto>> Handle(GetPatientByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await dbContext.Patients
            .AsNoTracking()
            .Where(p => p.Id == request.Id)
            .Select(p => new PatientDto(
                p.Id,
                p.Mrn,
                p.Name.FirstName,
                p.Name.LastName,
                p.Name.MiddleName,
                p.DateOfBirth,
                p.BiologicalSex.ToString(),
                p.Gender,
                p.BloodType.ToString(),
                p.PhoneNumber,
                p.Email,
                p.AddressLine,
                p.City,
                p.NationalId,
                p.IsActive,
                p.ConfidentialityLevel.ToString(),
                p.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        if (dto is null)
            return Result.Failure<PatientDto>(Error.NotFound("Patient.NotFound", $"Patient '{request.Id}' was not found."));

        var isSensitive = dto.ConfidentialityLevel != nameof(PatientConfidentialityLevel.Normal);

        await auditService.RecordAsync(
            isSensitive ? ClinicalAuditEventTypes.SensitivePatientChartAccessed : ClinicalAuditEventTypes.PatientChartViewed,
            AuditResults.Success,
            actorUserId: currentUser.UserId,
            actorUsername: currentUser.Username,
            patientId: dto.Id,
            entityType: nameof(Patient),
            entityId: dto.Id,
            cancellationToken: cancellationToken);

        return Result.Success(dto);
    }
}
