using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Outpatient;

// ---- Policy ----------------------------------------------------------------------------------

public sealed record OutpatientDispensingPolicyDto(
    Guid? Id,
    Guid? FacilityId,
    int RefillTolerancePercent,
    int DuplicateWindowDays,
    int DefaultValidityDays,
    int MaxRefills,
    bool AllowPharmacistOverride,
    bool AllowExternalPrescriptionEntry,
    string Source);

public interface IOutpatientDispensingPolicyResolver
{
    Task<OutpatientDispensingPolicyDto> ResolveAsync(Guid? facilityId, CancellationToken cancellationToken);
}

/// <summary>Facility row → enterprise row → built-in, the same three steps as every other pharmacy policy.</summary>
public sealed class OutpatientDispensingPolicyResolver(IApplicationDbContext dbContext) : IOutpatientDispensingPolicyResolver
{
    public async Task<OutpatientDispensingPolicyDto> ResolveAsync(Guid? facilityId, CancellationToken cancellationToken)
    {
        var rows = await dbContext.OutpatientDispensingPolicies.AsNoTracking()
            .Where(p => p.IsActive && (p.FacilityId == null || p.FacilityId == facilityId))
            .ToListAsync(cancellationToken);

        var row = rows.FirstOrDefault(p => p.FacilityId != null && p.FacilityId == facilityId)
                  ?? rows.FirstOrDefault(p => p.FacilityId == null);

        if (row is null)
        {
            var b = OutpatientDispensingPolicy.BuiltIn;
            return new OutpatientDispensingPolicyDto(
                null, null, b.TolerancePercent, b.DuplicateWindowDays, b.ValidityDays, b.MaxRefills,
                b.AllowOverride, b.AllowExternalEntry, "BuiltIn");
        }

        return new OutpatientDispensingPolicyDto(
            row.Id, row.FacilityId, row.RefillTolerancePercent, row.DuplicateWindowDays, row.DefaultValidityDaysValue,
            row.MaxRefills, row.AllowPharmacistOverride, row.AllowExternalPrescriptionEntry,
            row.FacilityId is null ? "Enterprise" : "Facility");
    }
}
[CrossFacilityByDesign(
    "FacilityId selects WHOSE policy to read, not which rows of a shared list to show. A pharmacist opening another site's configuration is doing configuration, gated by the same permission as the save alongside it.")]

public sealed record GetOutpatientDispensingPolicyQuery(Guid? FacilityId = null)
    : IQuery<Result<OutpatientDispensingPolicyDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:outpatient:read";
}

public sealed class GetOutpatientDispensingPolicyQueryHandler(IOutpatientDispensingPolicyResolver resolver)
    : IRequestHandler<GetOutpatientDispensingPolicyQuery, Result<OutpatientDispensingPolicyDto>>
{
    public async Task<Result<OutpatientDispensingPolicyDto>> Handle(
        GetOutpatientDispensingPolicyQuery request, CancellationToken cancellationToken) =>
        Result.Success(await resolver.ResolveAsync(request.FacilityId, cancellationToken));
}
[CrossFacilityByDesign(
    "FacilityId names the facility this record is written FOR, not a filter on a read. Scoping it would silently redirect the write to the caller's own site rather than narrow a result set, which is a different and worse failure than over-disclosure. Who may write for another facility is answered by the permission on this request.")]

public sealed record SaveOutpatientDispensingPolicyCommand(
    Guid? FacilityId,
    int RefillTolerancePercent,
    int DuplicateWindowDays,
    int DefaultValidityDays,
    int MaxRefills,
    bool AllowPharmacistOverride,
    bool AllowExternalPrescriptionEntry) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:outpatient:govern";

    public string EntityName => "OutpatientDispensingPolicy";

    public string? EntityId => FacilityId?.ToString();

    public string? Summary => FacilityId is null
        ? "Enterprise outpatient dispensing policy saved"
        : "Facility outpatient dispensing policy saved";
}

public sealed class SaveOutpatientDispensingPolicyCommandValidator : AbstractValidator<SaveOutpatientDispensingPolicyCommand>
{
    public SaveOutpatientDispensingPolicyCommandValidator()
    {
        RuleFor(x => x.RefillTolerancePercent).InclusiveBetween(1, 100);
        RuleFor(x => x.DuplicateWindowDays).InclusiveBetween(0, 365);
        RuleFor(x => x.DefaultValidityDays).InclusiveBetween(1, 730);
        RuleFor(x => x.MaxRefills).InclusiveBetween(0, 60);
    }
}

public sealed class SaveOutpatientDispensingPolicyCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SaveOutpatientDispensingPolicyCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SaveOutpatientDispensingPolicyCommand request, CancellationToken cancellationToken)
    {
        if (request.FacilityId is { } facilityId
            && !await dbContext.Facilities.AsNoTracking().AnyAsync(f => f.Id == facilityId, cancellationToken))
        {
            return Result.Failure<Guid>(Error.NotFound("Facility.NotFound", "The requested facility does not exist."));
        }

        var existing = await dbContext.OutpatientDispensingPolicies
            .FirstOrDefaultAsync(p => p.FacilityId == request.FacilityId, cancellationToken);

        if (existing is null)
        {
            existing = OutpatientDispensingPolicy.Create(
                request.FacilityId, request.RefillTolerancePercent, request.DuplicateWindowDays,
                request.DefaultValidityDays, request.MaxRefills, request.AllowPharmacistOverride,
                request.AllowExternalPrescriptionEntry);

            dbContext.OutpatientDispensingPolicies.Add(existing);
        }
        else
        {
            existing.Update(
                request.RefillTolerancePercent, request.DuplicateWindowDays, request.DefaultValidityDays,
                request.MaxRefills, request.AllowPharmacistOverride, request.AllowExternalPrescriptionEntry);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(existing.Id);
    }
}

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record OutpatientPrescriptionFillDto(
    Guid Id,
    Guid DispenseId,
    string DispenseNumber,
    int FillNumber,
    decimal Quantity,
    int? DaysSupply,
    DateTimeOffset FilledAt,
    Guid FilledByUserId,
    string FilledByName,
    RefillBlockReason? OverriddenBlock,
    Guid? OverrideReasonItemId,
    string? OverrideReasonName);

public sealed record OutpatientPrescriptionDto(
    Guid Id,
    Guid PharmacyOrderId,
    Guid PatientId,
    string PatientName,
    string? PatientMrn,
    Guid? MedicationConceptId,
    string MedicationDisplay,
    string? DoseDisplay,
    string? FrequencyDisplay,
    OutpatientPrescriptionStatus Status,
    DateOnly ValidFrom,
    DateOnly ValidUntil,
    decimal QuantityPerFill,
    int? DaysSupply,
    int RefillsAllowed,
    int FillsAllowed,
    int FillsUsed,
    int FillsRemaining,
    DateTimeOffset? LastFilledAt,
    DateTimeOffset? EarliestNextFill,
    bool IsExternal,
    string? ExternalPrescriberName,
    string? ExternalPrescriberLicence,
    string? ExternalDocumentReference,
    IReadOnlyList<OutpatientPrescriptionFillDto> Fills);

/// <summary>What stands in the way of filling now, and whether a pharmacist may go past it.</summary>
public sealed record RefillEligibilityDto(
    Guid OutpatientPrescriptionId,
    RefillBlockReason Block,
    bool IsBlocked,
    bool IsOverridable,
    DateTimeOffset? EarliestNextFill,
    int FillsRemaining,
    int NextFillNumber,
    string? DuplicateMedicationDisplay,
    DateTimeOffset? DuplicateDispensedAt);

// ---- Reader ----------------------------------------------------------------------------------

internal static class OutpatientPrescriptionReader
{
    internal static async Task<List<OutpatientPrescriptionDto>> BuildAsync(
        IApplicationDbContext dbContext,
        IQueryable<OutpatientPrescription> query,
        int tolerancePercent,
        CancellationToken cancellationToken)
    {
        var rows = await query
            .Select(p => new
            {
                Prescription = p,
                Order = dbContext.PharmacyOrders.Where(o => o.Id == p.PharmacyOrderId)
                    .Select(o => new { o.MedicationDisplay, o.DoseDisplay, o.FrequencyDisplay })
                    .FirstOrDefault(),
                Patient = dbContext.Patients.Where(x => x.Id == p.PatientId)
                    .Select(x => new { x.Mrn, x.Name.FirstName, x.Name.LastName })
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        if (rows.Count == 0)
            return [];

        var ids = rows.Select(r => r.Prescription.Id).ToList();

        var fills = await dbContext.OutpatientPrescriptionFills.AsNoTracking()
            .Where(f => ids.Contains(f.OutpatientPrescriptionId))
            .Select(f => new
            {
                Fill = f,
                DispenseNumber = dbContext.Dispenses.Where(d => d.Id == f.DispenseId).Select(d => d.Number).FirstOrDefault(),
                FilledByName = dbContext.AppUsers.Where(u => u.Id == f.FilledByUserId)
                    .Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault(),
                ReasonName = f.OverrideReasonItemId == null
                    ? null
                    : dbContext.ClinicalCatalogItems.Where(i => i.Id == f.OverrideReasonItemId).Select(i => i.NameEn).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var fillsByPrescription = fills
            .GroupBy(f => f.Fill.OutpatientPrescriptionId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<OutpatientPrescriptionFillDto>)g
                    .OrderBy(f => f.Fill.FillNumber)
                    .Select(f => new OutpatientPrescriptionFillDto(
                        f.Fill.Id,
                        f.Fill.DispenseId,
                        f.DispenseNumber ?? string.Empty,
                        f.Fill.FillNumber,
                        f.Fill.Quantity,
                        f.Fill.DaysSupply,
                        f.Fill.FilledAt,
                        f.Fill.FilledByUserId,
                        f.FilledByName ?? string.Empty,
                        f.Fill.OverriddenBlock,
                        f.Fill.OverrideReasonItemId,
                        f.ReasonName))
                    .ToList());

        return rows
            .Select(r => new OutpatientPrescriptionDto(
                r.Prescription.Id,
                r.Prescription.PharmacyOrderId,
                r.Prescription.PatientId,
                r.Patient is null ? string.Empty : $"{r.Patient.FirstName} {r.Patient.LastName}",
                r.Patient?.Mrn,
                r.Prescription.MedicationConceptId,
                r.Order?.MedicationDisplay ?? string.Empty,
                r.Order?.DoseDisplay,
                r.Order?.FrequencyDisplay,
                r.Prescription.Status,
                r.Prescription.ValidFrom,
                r.Prescription.ValidUntil,
                r.Prescription.QuantityPerFill,
                r.Prescription.DaysSupply,
                r.Prescription.RefillsAllowed,
                r.Prescription.FillsAllowed,
                r.Prescription.FillsUsed,
                r.Prescription.FillsRemaining,
                r.Prescription.LastFilledAt,
                OutpatientRefillRules.EarliestNextFill(
                    r.Prescription.LastFilledAt, r.Prescription.DaysSupply, tolerancePercent),
                r.Prescription.IsExternal,
                r.Prescription.ExternalPrescriberName,
                r.Prescription.ExternalPrescriberLicence,
                r.Prescription.ExternalDocumentReference,
                fillsByPrescription.GetValueOrDefault(r.Prescription.Id, [])))
            .ToList();
    }
}

// ---- Queries ---------------------------------------------------------------------------------

/// <summary>
/// Prescriptions for a patient, or the one on an order. The refill history rides along on each, so
/// the profile screen (HIS-065) needs one call rather than one per prescription.
/// </summary>
[CrossFacilityByDesign(
    "NOT SETTLED (HIS-150). This reads across facilities today and nobody has decided that it should. It is an ordinary read over people, money or analytics, so the likely correct answer is IFacilityScopedReportQuery -- but making that change alters behaviour and is the follow-on, not this classification pass. Counted by FacilityScopeCoverageTests so it cannot be quietly forgotten.",
    Pending = true)]
public sealed record OutpatientPrescriptionsQuery(
    Guid? PatientId = null,
    Guid? PharmacyOrderId = null,
    bool OpenOnly = false,
    Guid? FacilityId = null,
    int Limit = 100) : IQuery<Result<IReadOnlyList<OutpatientPrescriptionDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:outpatient:read";
}

public sealed class OutpatientPrescriptionsQueryValidator : AbstractValidator<OutpatientPrescriptionsQuery>
{
    public OutpatientPrescriptionsQueryValidator()
    {
        RuleFor(x => x.Limit).InclusiveBetween(1, 500);
        RuleFor(x => x).Must(q => q.PatientId is not null || q.PharmacyOrderId is not null)
            .WithMessage("Ask for a patient's prescriptions or an order's, not for all of them.");
    }
}

public sealed class OutpatientPrescriptionsQueryHandler(
    IApplicationDbContext dbContext, IOutpatientDispensingPolicyResolver policies, IDateTimeProvider clock)
    : IRequestHandler<OutpatientPrescriptionsQuery, Result<IReadOnlyList<OutpatientPrescriptionDto>>>
{
    public async Task<Result<IReadOnlyList<OutpatientPrescriptionDto>>> Handle(
        OutpatientPrescriptionsQuery request, CancellationToken cancellationToken)
    {
        var policy = await policies.ResolveAsync(request.FacilityId, cancellationToken);

        var query = dbContext.OutpatientPrescriptions.AsNoTracking();

        if (request.PatientId is { } patientId)
            query = query.Where(p => p.PatientId == patientId);

        if (request.PharmacyOrderId is { } orderId)
            query = query.Where(p => p.PharmacyOrderId == orderId);

        if (request.OpenOnly)
        {
            // Bounded by the date as well as the status (HIS-210). The sweep advances Active -> Expired
            // daily, so between runs a prescription whose window closed at midnight would still read
            // Active and appear here -- an entry guaranteed to refuse at the counter.
            //
            // This does NOT make the status a second authority on whether a fill is allowed; it makes the
            // LIST agree with the authority that already decides that. RefillBlock checks
            // today > validUntil before it looks at the status at all, so a prescription excluded here
            // is exactly one the counter would have refused.
            var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

            query = query.Where(p => p.Status == OutpatientPrescriptionStatus.Active && p.ValidUntil >= today);
        }

        // Newest first by validity, then by id: SQLite cannot order by a DateTimeOffset, and
        // ValidFrom is a DateOnly, so this ordering holds on both providers.
        var rows = await OutpatientPrescriptionReader.BuildAsync(
            dbContext,
            query.OrderByDescending(p => p.ValidFrom).ThenByDescending(p => p.Id).Take(request.Limit),
            policy.RefillTolerancePercent,
            cancellationToken);

        return Result.Success<IReadOnlyList<OutpatientPrescriptionDto>>(rows);
    }
}

/// <summary>
/// Whether this prescription may be filled right now, and if not, what would have to change. The
/// counter screen asks before it offers the refill button, so a pharmacist learns the refusal before
/// they have counted out the tablets.
/// </summary>
public sealed record CheckRefillEligibilityQuery(Guid OutpatientPrescriptionId)
    : IQuery<Result<RefillEligibilityDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:outpatient:read";
}

public sealed class CheckRefillEligibilityQueryHandler(
    IApplicationDbContext dbContext, IOutpatientRefillGate gate)
    : IRequestHandler<CheckRefillEligibilityQuery, Result<RefillEligibilityDto>>
{
    public async Task<Result<RefillEligibilityDto>> Handle(
        CheckRefillEligibilityQuery request, CancellationToken cancellationToken)
    {
        var prescription = await dbContext.OutpatientPrescriptions.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.OutpatientPrescriptionId, cancellationToken);

        if (prescription is null)
        {
            return Result.Failure<RefillEligibilityDto>(
                Error.NotFound("OutpatientPrescription.NotFound", "This prescription does not exist."));
        }

        var order = await dbContext.PharmacyOrders.AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == prescription.PharmacyOrderId, cancellationToken);

        var check = await gate.CheckAsync(order, prescription, cancellationToken);

        return Result.Success(check.ToDto(prescription));
    }
}

// ---- Create ----------------------------------------------------------------------------------

/// <summary>
/// Turns a pharmacy order into an outpatient prescription: what one fill supplies, how many times,
/// between which dates (spec §13). Separate from intake because the quantity and the repeats are a
/// pharmacy reading of the prescription -- the EMR order carries the clinical intent, not the supply
/// plan.
/// </summary>
public sealed record CreateOutpatientPrescriptionCommand(
    Guid PharmacyOrderId,
    decimal QuantityPerFill,
    int RefillsAllowed,
    int? DaysSupply = null,
    DateOnly? ValidFrom = null,
    DateOnly? ValidUntil = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:outpatient:manage";

    public string EntityName => "OutpatientPrescription";

    public string? EntityId => PharmacyOrderId.ToString();
}

public sealed class CreateOutpatientPrescriptionCommandValidator : AbstractValidator<CreateOutpatientPrescriptionCommand>
{
    public CreateOutpatientPrescriptionCommandValidator()
    {
        RuleFor(x => x.PharmacyOrderId).NotEmpty();
        RuleFor(x => x.QuantityPerFill).GreaterThan(0);
        RuleFor(x => x.RefillsAllowed).InclusiveBetween(0, 60);
        RuleFor(x => x.DaysSupply).GreaterThan(0).When(x => x.DaysSupply is not null);
    }
}

public sealed class CreateOutpatientPrescriptionCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IOutpatientDispensingPolicyResolver policies,
    IDateTimeProvider clock)
    : IRequestHandler<CreateOutpatientPrescriptionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateOutpatientPrescriptionCommand request, CancellationToken cancellationToken)
    {
        var order = await dbContext.PharmacyOrders.AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == request.PharmacyOrderId && o.IsCurrentVersion, cancellationToken);

        if (order is null)
        {
            return Result.Failure<Guid>(Error.NotFound(
                "PharmacyOrder.NotFound", "The requested pharmacy order does not exist, or is not the current version."));
        }

        if (await dbContext.OutpatientPrescriptions.AsNoTracking()
                .AnyAsync(p => p.PharmacyOrderId == order.Id, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Conflict(
                "OutpatientPrescription.Exists", "This order already has an outpatient prescription."));
        }

        var facilityId = await FacilityOfAsync(dbContext, order.PharmacyLocationId, cancellationToken);
        var policy = await policies.ResolveAsync(facilityId, cancellationToken);

        if (request.RefillsAllowed > policy.MaxRefills)
        {
            return Result.Failure<Guid>(Error.Validation(
                "OutpatientPrescription.TooManyRefills",
                $"This facility allows at most {policy.MaxRefills} refills on a prescription."));
        }

        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var validFrom = request.ValidFrom ?? (order.StartDate > today ? order.StartDate : today);
        var validUntil = request.ValidUntil ?? validFrom.AddDays(policy.DefaultValidityDays);

        if (validUntil < validFrom)
        {
            return Result.Failure<Guid>(Error.Validation(
                "OutpatientPrescription.InvalidWindow", "A prescription cannot expire before it starts."));
        }

        OutpatientPrescription prescription;

        try
        {
            prescription = OutpatientPrescription.Create(
                order.Id, order.PatientId, order.MedicationConceptId, validFrom, validUntil,
                request.QuantityPerFill, request.RefillsAllowed, request.DaysSupply);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("OutpatientPrescription.Invalid", ex.Message));
        }

        dbContext.OutpatientPrescriptions.Add(prescription);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(prescription.Id);
    }

    internal static Task<Guid?> FacilityOfAsync(
        IApplicationDbContext dbContext, Guid? pharmacyLocationId, CancellationToken cancellationToken) =>
        pharmacyLocationId is not { } locationId
            ? Task.FromResult<Guid?>(null)
            : dbContext.PharmacyLocations.AsNoTracking()
                .Where(l => l.Id == locationId)
                .Select(l => dbContext.Warehouses.Where(w => w.Id == l.WarehouseId).Select(w => w.FacilityId).FirstOrDefault())
                .FirstOrDefaultAsync(cancellationToken);
}

// ---- External (paper) prescription -----------------------------------------------------------

/// <summary>
/// A prescription written somewhere else, entered from paper (spec §13). It creates the whole chain
/// in one go -- an outpatient <see cref="MedicationOrder"/> marked as such, the pharmacy order the
/// queue works from, and the prescription itself -- because a dispense has to hang off a real order
/// whatever door it came through, and half a chain would be a dispense with no clinical record.
///
/// Gated on the facility's policy: entering somebody else's prescription is a legal question, and
/// the answer is "no" until a policy says otherwise.
/// </summary>
public sealed record EnterExternalPrescriptionCommand(
    Guid PatientId,
    Guid EncounterId,
    Guid PharmacyLocationId,
    string MedicationName,
    string Dose,
    MedicationRoute Route,
    string Frequency,
    decimal QuantityPerFill,
    int RefillsAllowed,
    string ExternalPrescriberName,
    string? ExternalPrescriberLicence = null,
    string? ExternalDocumentReference = null,
    Guid? MedicationConceptId = null,
    string? Strength = null,
    int? DaysSupply = null,
    DateOnly? ValidFrom = null,
    DateOnly? ValidUntil = null,
    string? Instructions = null,
    /// <summary>
    /// The unit <see cref="QuantityPerFill"/> is counted in (spec §5.2; HIS-110). Null keeps the old
    /// behaviour exactly — the product's default unit — and puts the prescription on the
    /// unmapped-quantity report until somebody says which unit a prescriber meant.
    /// </summary>
    Guid? QuantityUnitOfMeasureId = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:outpatient:enter-external";

    public string EntityName => "OutpatientPrescription";

    public string? EntityId => PatientId.ToString();

    public string? Summary => $"External prescription entered for {MedicationName}";
}

public sealed class EnterExternalPrescriptionCommandValidator : AbstractValidator<EnterExternalPrescriptionCommand>
{
    public EnterExternalPrescriptionCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.EncounterId).NotEmpty();
        RuleFor(x => x.PharmacyLocationId).NotEmpty();
        RuleFor(x => x.MedicationName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Dose).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Frequency).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ExternalPrescriberName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ExternalPrescriberLicence).MaximumLength(100);
        RuleFor(x => x.ExternalDocumentReference).MaximumLength(200);
        RuleFor(x => x.QuantityPerFill).GreaterThan(0);
        RuleFor(x => x.RefillsAllowed).InclusiveBetween(0, 60);
        RuleFor(x => x.DaysSupply).GreaterThan(0).When(x => x.DaysSupply is not null);
        RuleFor(x => x.Instructions).MaximumLength(2000);
    }
}

public sealed class EnterExternalPrescriptionCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IOutpatientDispensingPolicyResolver policies,
    ICurrentUserService currentUser,
    IDateTimeProvider clock)
    : IRequestHandler<EnterExternalPrescriptionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(EnterExternalPrescriptionCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } pharmacistId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var location = await dbContext.PharmacyLocations.AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == request.PharmacyLocationId && l.IsActive, cancellationToken);

        if (location is null)
        {
            return Result.Failure<Guid>(Error.Validation(
                "Outpatient.InvalidLocation", "The selected pharmacy location is not active."));
        }

        var facilityId = await CreateOutpatientPrescriptionCommandHandler.FacilityOfAsync(
            dbContext, request.PharmacyLocationId, cancellationToken);
        var policy = await policies.ResolveAsync(facilityId, cancellationToken);

        if (!policy.AllowExternalPrescriptionEntry)
        {
            return Result.Failure<Guid>(Error.Forbidden(
                "Outpatient.ExternalEntryNotAllowed",
                "This facility's policy does not allow entering prescriptions written elsewhere."));
        }

        if (request.RefillsAllowed > policy.MaxRefills)
        {
            return Result.Failure<Guid>(Error.Validation(
                "OutpatientPrescription.TooManyRefills",
                $"This facility allows at most {policy.MaxRefills} refills on a prescription."));
        }

        if (!await dbContext.Patients.AsNoTracking().AnyAsync(p => p.Id == request.PatientId, cancellationToken))
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", "The requested patient does not exist."));

        if (!await dbContext.Encounters.AsNoTracking()
                .AnyAsync(e => e.Id == request.EncounterId && e.PatientId == request.PatientId, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Validation(
                "Outpatient.InvalidEncounter", "The encounter does not belong to this patient."));
        }

        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var validFrom = request.ValidFrom ?? today;
        var validUntil = request.ValidUntil ?? validFrom.AddDays(policy.DefaultValidityDays);

        if (validUntil < validFrom)
        {
            return Result.Failure<Guid>(Error.Validation(
                "OutpatientPrescription.InvalidWindow", "A prescription cannot expire before it starts."));
        }

        MedicationOrder clinicalOrder;
        PharmacyOrder pharmacyOrder;
        OutpatientPrescription prescription;

        try
        {
            // The prescriber of record is the pharmacist who entered it; who actually wrote it is on
            // the prescription, by name and licence. Attributing the clinical decision to a
            // pharmacist who did not make it would be worse than naming an outside prescriber.
            clinicalOrder = MedicationOrder.Create(
                request.PatientId,
                request.EncounterId,
                request.MedicationName,
                request.Dose,
                request.Route,
                request.Frequency,
                validFrom,
                pharmacistId,
                MedicationSource.Outpatient,
                strength: request.Strength,
                endDate: validUntil,
                instructions: request.Instructions);

            dbContext.MedicationOrders.Add(clinicalOrder);

            var display = string.IsNullOrWhiteSpace(request.Strength)
                ? request.MedicationName
                : $"{request.MedicationName} {request.Strength}";

            pharmacyOrder = PharmacyOrder.Create(
                clinicalOrder.Id,
                request.PatientId,
                request.EncounterId,
                display,
                request.Route,
                validFrom,
                now,
                request.MedicationConceptId,
                request.Dose,
                frequencyDisplay: request.Frequency,
                endDate: validUntil,
                requestedQuantity: request.QuantityPerFill,
                instructions: request.Instructions,
                quantityUnitOfMeasureId: request.QuantityUnitOfMeasureId);

            pharmacyOrder.AssignToLocation(request.PharmacyLocationId);
            dbContext.PharmacyOrders.Add(pharmacyOrder);

            prescription = OutpatientPrescription.Create(
                pharmacyOrder.Id, request.PatientId, request.MedicationConceptId, validFrom, validUntil,
                request.QuantityPerFill, request.RefillsAllowed, request.DaysSupply);

            prescription.MarkExternal(
                request.ExternalPrescriberName, request.ExternalPrescriberLicence, request.ExternalDocumentReference);

            dbContext.OutpatientPrescriptions.Add(prescription);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("OutpatientPrescription.Invalid", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(prescription.Id);
    }
}
