using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PatientBilling;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Encounters.Commands.OpenEncounter;

public sealed class OpenEncounterCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    IPhysicianClinicalStatusProvider physicianClinicalStatusProvider)
    : IRequestHandler<OpenEncounterCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(OpenEncounterCommand request, CancellationToken cancellationToken)
    {
        var patientExists = await dbContext.Patients.AsNoTracking()
            .AnyAsync(p => p.Id == request.PatientId, cancellationToken);

        if (!patientExists)
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        if (request.ProviderId is { } providerId)
        {
            var providerCheck = await CheckProviderClinicalStatusAsync(providerId, cancellationToken);
            if (providerCheck is not null)
                return Result.Failure<Guid>(providerCheck);
        }

        var encounter = Encounter.Create(
            request.PatientId,
            request.EncounterType,
            request.Reason,
            request.Facility,
            dateTimeProvider.UtcNow,
            request.ChiefComplaint,
            request.Department,
            request.ProviderId,
            request.Location,
            request.DepartmentItemId,
            request.FacilityItemId);

        var repository = unitOfWork.Repository<Encounter>();
        await repository.AddAsync(encounter, cancellationToken);

        // The department's consultation fee is charged with the visit, in the same save.
        await VisitCharges.CaptureConsultationAsync(dbContext, unitOfWork, encounter, encounter.StartedAt, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(encounter.Id);
    }

    /// <summary>
    /// Spec §131's worked example, realized in-process: if <paramref name="providerId"/> resolves to a
    /// real HR-tracked Employee, refuse the encounter when that employee is no longer an active clinical
    /// staff member, or when every clinical privilege ever granted to them is currently
    /// Suspended/Revoked/Expired. <c>Encounter.ProviderId</c> has no clean link to which specific privilege
    /// an encounter needs, so "all privileges closed out" is the honest, conservative stand-in for "the
    /// relevant privilege is unavailable" -- an employee who legitimately holds zero clinical privileges
    /// (e.g. non-physician staff, or one not yet privileged in this system) is deliberately NOT blocked by
    /// this fallback, since count == 0 fails the "every privilege" check. A <paramref name="providerId"/>
    /// that does not resolve to any Employee at all does not block either -- ProviderId is deliberately a
    /// loose, non-FK-enforced field (spec-noted: not every encounter has an HR-tracked provider), and this
    /// check must preserve that looseness rather than invent new FK enforcement.
    /// </summary>
    private async Task<Error?> CheckProviderClinicalStatusAsync(Guid providerId, CancellationToken cancellationToken)
    {
        var status = await physicianClinicalStatusProvider.GetAsync(providerId, cancellationToken);

        if (status is null)
            return null;

        if (!status.IsActive || status.EmploymentStatus != "Active")
        {
            return Error.Conflict(
                "Encounter.ProviderNotActive",
                $"Provider '{providerId}' is not an active clinical staff member and cannot be assigned to a new encounter.");
        }

        if (status.Privileges.Count > 0 && status.Privileges.All(p => p.Status is "Suspended" or "Revoked" or "Expired"))
        {
            return Error.Conflict(
                "Encounter.ProviderPrivilegesUnavailable",
                $"Provider '{providerId}' has no currently active clinical privileges and cannot be assigned to a new encounter.");
        }

        return null;
    }
}
