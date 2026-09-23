using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.MedicationOrders.Commands.PrescribeMedication;

/// <summary>
/// Writes a medication order — and since HIS-154, checks that the person writing it is allowed to.
///
/// <para>
/// <b>What was missing.</b> Every credential check in the medication chain checked the person
/// <em>handling</em> the medicine and none checked the person who <em>ordered</em> it. Pharmacy consults
/// HR's credentialing data before verifying and before dispensing; <c>Features/Emr/MedicationOrders</c>
/// contained no reference to a privilege, a credential or a licence at all. HIS-098 shipped under the
/// title <i>"a licence, not a job title, is what makes dispensing lawful"</i> — the same sentence is at
/// least as true of prescribing.
/// </para>
/// </summary>
public sealed class PrescribeMedicationCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    ICurrentEmployeeResolver currentEmployeeResolver,
    IPhysicianClinicalStatusProvider physicianClinicalStatusProvider)
    : IRequestHandler<PrescribeMedicationCommand, Result<Guid>>
{
    /// <summary>The only employment status this gate accepts. <c>OpenEncounterCommandHandler</c> compares
    /// the same literal; named here so the two are greppable together, without widening into the
    /// credential model (HIS-154's out-of-scope).</summary>
    private const string ActiveEmploymentStatus = "Active";

    public async Task<Result<Guid>> Handle(PrescribeMedicationCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var prescriberCheck = await CheckPrescriberClinicalStatusAsync(cancellationToken);

        if (prescriberCheck is not null)
            return Result.Failure<Guid>(prescriberCheck);

        var encounterExists = await dbContext.Encounters.AsNoTracking()
            .AnyAsync(e => e.Id == request.EncounterId && e.PatientId == request.PatientId, cancellationToken);

        if (!encounterExists)
            return Result.Failure<Guid>(Error.Validation("MedicationOrder.InvalidEncounter", "The specified encounter does not exist for this patient."));

        // Structured prescribing (policy §11): the medication definition resolves the name/
        // generic/strength snapshots; the definition id stays the authoritative relationship.
        var medicationName = request.MedicationName;
        var genericName = request.GenericName;
        var strength = request.Strength;
        if (request.MedicationDefinitionId is { } medicationDefinitionId)
        {
            var definition = await dbContext.MedicationDefinitions.AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == medicationDefinitionId && m.IsActive, cancellationToken);
            if (definition is null)
                return Result.Failure<Guid>(Error.Validation(
                    "MedicationOrder.InvalidMedication", "The selected medication is not an active catalog entry."));

            medicationName = definition.NameEn;
            genericName ??= definition.GenericName;
            strength ??= definition.Strength;
        }

        MedicationOrder order;

        try
        {
            order = MedicationOrder.Create(
                request.PatientId,
                request.EncounterId,
                medicationName!,
                request.Dose,
                request.Route,
                request.Frequency,
                request.StartDate,
                currentUser.UserId.Value,
                request.Source,
                genericName,
                request.Brand,
                strength,
                request.Duration,
                request.Timing,
                request.EndDate,
                request.Indication,
                request.Instructions,
                request.MedicationDefinitionId,
                request.DoseValue,
                request.DoseUnitItemId,
                request.FrequencyItemId,
                request.DurationDays,
                request.IndicationDiagnosisId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("MedicationOrder.InvalidRequest", ex.Message));
        }

        var repository = unitOfWork.Repository<MedicationOrder>();
        await repository.AddAsync(order, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(order.Id);
    }

    /// <summary>
    /// The prescriber gate (HIS-154), modelled on <c>OpenEncounterCommandHandler</c>'s provider check but
    /// <b>not copied from it verbatim</b> — see the privilege test below.
    ///
    /// <para>
    /// <b>The identity hop that makes or breaks this check.</b> <c>MedicationOrder.PrescriberId</c> is
    /// <c>currentUser.UserId</c> — an <b>AppUser</b> id — while
    /// <see cref="IPhysicianClinicalStatusProvider.GetAsync"/> takes an <b>Employee</b> id. Passing one as
    /// the other would resolve nothing, return null every time, fail open every time, and leave a gate
    /// that enforces nothing while every test it has passes. So the caller's employee row is resolved
    /// first, through the same <see cref="ICurrentEmployeeResolver"/> the rest of the codebase uses.
    /// </para>
    ///
    /// <para>
    /// <b>Fail-open is inherited deliberately, and only where the encounter gate documents a reason.</b>
    /// A caller who resolves to no employee, or to an employee HR does not track, is not blocked: the
    /// encounter gate's stated rationale is that a provider reference is deliberately loose and "this
    /// check must preserve that looseness rather than invent new FK enforcement", and the argument
    /// transfers — a deployment whose HR privileges are not loaded must not have every prescription
    /// refused. Failing closed there would fail on <em>configuration</em> rather than on credentials, and
    /// would take a hospital's prescribing down.
    /// </para>
    ///
    /// <para>
    /// <b>What is NOT inherited is the shape of the privilege test.</b> The encounter gate blocks when
    /// <c>Privileges.All(p =&gt; p.Status is "Suspended" or "Revoked" or "Expired")</c> — a negative test
    /// over an enumerated list, so any status outside that list counts as a live privilege. The list is
    /// exhaustive today, because <c>PrivilegeGrantStatus</c> has exactly four values and those are the
    /// three that are not <c>Active</c>. But the status crosses this boundary as a <b>string</b>, so
    /// nothing makes the compiler notice when a fifth is added, and a <c>"Pending"</c> or
    /// <c>"UnderReview"</c> grant would silently become a licence to prescribe. This asks the positive
    /// question instead — block unless at least one privilege is <c>Active</c> — so a status nobody here
    /// has heard of <b>refuses</b>.
    /// </para>
    /// </summary>
    private async Task<Error?> CheckPrescriberClinicalStatusAsync(CancellationToken cancellationToken)
    {
        var employeeResult = await currentEmployeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return null;

        var status = await physicianClinicalStatusProvider.GetAsync(employeeResult.Value.Id, cancellationToken);

        if (status is null)
            return null;

        if (!status.IsActive || status.EmploymentStatus != ActiveEmploymentStatus)
        {
            return Error.Conflict(
                "MedicationOrder.PrescriberNotActive",
                "You are not an active clinical staff member and cannot prescribe.");
        }

        // Count > 0 is the encounter gate's guard, kept for its stated reason: an employee who
        // legitimately holds no clinical privileges in this system is not blocked by a privilege rule.
        if (status.Privileges.Count > 0
            && !status.Privileges.Any(p => p.Status == nameof(PrivilegeGrantStatus.Active)))
        {
            return Error.Conflict(
                "MedicationOrder.PrescriberPrivilegesUnavailable",
                "You have no currently active clinical privileges and cannot prescribe.");
        }

        return null;
    }
}
