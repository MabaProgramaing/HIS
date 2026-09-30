using FluentValidation;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Discharge;

// ---- Discharge medication (spec §30; HIS-095) ---------------------------------------------------
//
// The take-home supply, and the one status discharge planning reads. Everything here exists so that
// "medication ready" is true when it is said: the status is computed from the lines, never typed;
// an empty plan is NotStarted rather than vacuously Ready; and a plan with three of four medicines
// bagged is PartiallyReady, which is a value most systems do not have and is exactly the state a
// patient goes home in without their anticoagulant.

public sealed record DischargeLineDto(
    Guid Id,
    Guid? MedicationOrderId,
    Guid? PharmacyOrderId,
    string MedicationDisplay,
    decimal QuantityToSupply,
    int? DaysSupply,
    bool IsSupplied,
    DateTimeOffset? SuppliedAt,
    Guid? DispenseId,
    Guid? CounselingRecordId,
    DateTimeOffset? LabelPrintedAt,
    string? Notes);

public sealed record DischargePlanDto(
    Guid Id,
    Guid PatientId,
    string PatientName,
    string? Mrn,
    Guid EncounterId,
    Guid? WardId,
    string? WardName,
    Guid? DischargeSummaryId,
    DischargeMedicationStatus Status,
    DateTimeOffset StartedAt,
    DateTimeOffset? ReadyAt,
    int LineCount,
    int SuppliedCount,
    bool AllowsDischarge,
    string? Notes,
    IReadOnlyList<DischargeLineDto> Lines);

// ---- Intake --------------------------------------------------------------------------------------

/// <summary>
/// Opens the pharmacy's take-home plan when a discharge summary is finalized (spec §30; HIS-095),
/// idempotent on the summary id.
///
/// The plan opens empty, and empty means <see cref="DischargeMedicationStatus.NotStarted"/> — not
/// Ready. Discharge planning learns that pharmacy has the discharge before pharmacy has done
/// anything about it, which is the only honest order for those two facts.
/// </summary>
public sealed class DischargeSummaryPharmacyIntakeHandler(
    IApplicationDbContext dbContext, IInboxGuard inbox, IDateTimeProvider clock)
    : INotificationHandler<DomainEventNotification<DischargeSummaryFinalizedDomainEvent>>
{
    internal const string InboxSource = "emr";

    internal const string InboxMessageType = "DischargeSummaryFinalized";

    public async Task Handle(
        DomainEventNotification<DischargeSummaryFinalizedDomainEvent> notification,
        CancellationToken cancellationToken)
    {
        var summaryId = notification.DomainEvent.DischargeSummaryId;
        var messageId = summaryId.ToString("N");

        if (await inbox.AlreadyProcessedAsync(messageId, InboxSource, cancellationToken))
            return;

        var summary = await dbContext.DischargeSummaries.AsNoTracking()
            .Where(s => s.Id == summaryId)
            .Select(s => new { s.Id, s.PatientId, s.EncounterId })
            .FirstOrDefaultAsync(cancellationToken);

        if (summary is null)
            return;

        var exists = await dbContext.PharmacyDischargePlans.AsNoTracking()
            .AnyAsync(p => p.EncounterId == summary.EncounterId, cancellationToken);

        if (!exists)
        {
            dbContext.PharmacyDischargePlans.Add(
                PharmacyDischargePlan.Open(summary.PatientId, summary.EncounterId, clock.UtcNow, summary.Id));
        }

        await inbox.MarkProcessedAsync(
            messageId, InboxSource, InboxMessageType, exists ? "already-open" : "opened", cancellationToken);
    }
}

// ---- Reads ---------------------------------------------------------------------------------------

internal static class DischargePlanReader
{
    internal static async Task<List<DischargePlanDto>> BuildAsync(
        IApplicationDbContext dbContext, IQueryable<PharmacyDischargePlan> query, CancellationToken cancellationToken)
    {
        var rows = await query
            .Select(p => new
            {
                Plan = p,
                PatientName = dbContext.Patients.Where(x => x.Id == p.PatientId)
                    .Select(x => x.Name.FirstName + " " + x.Name.LastName).FirstOrDefault(),
                Mrn = dbContext.Patients.Where(x => x.Id == p.PatientId).Select(x => x.Mrn).FirstOrDefault(),
                WardId = dbContext.Admissions.Where(a => a.PatientId == p.PatientId && a.Status == AdmissionStatus.Active)
                    .Select(a => (Guid?)a.WardId).FirstOrDefault(),
                Lines = p.Lines.ToList(),
            })
            .ToListAsync(cancellationToken);

        var wardIds = rows.Where(r => r.WardId is not null).Select(r => r.WardId!.Value).Distinct().ToList();

        var wardNames = await dbContext.Wards.AsNoTracking()
            .Where(w => wardIds.Contains(w.Id))
            .ToDictionaryAsync(w => w.Id, w => w.NameEn, cancellationToken);

        return rows
            .Select(r => new DischargePlanDto(
                r.Plan.Id,
                r.Plan.PatientId,
                r.PatientName ?? string.Empty,
                r.Mrn,
                r.Plan.EncounterId,
                r.WardId,
                r.WardId is { } id && wardNames.TryGetValue(id, out var name) ? name : null,
                r.Plan.DischargeSummaryId,
                r.Plan.Status,
                r.Plan.StartedAt,
                r.Plan.ReadyAt,
                r.Lines.Count,
                r.Lines.Count(l => l.IsSupplied),
                DischargeStatusRules.AllowsDischarge(r.Plan.Status),
                r.Plan.Notes,
                r.Lines
                    .OrderBy(l => l.MedicationDisplay)
                    .Select(l => new DischargeLineDto(
                        l.Id,
                        l.MedicationOrderId,
                        l.PharmacyOrderId,
                        l.MedicationDisplay,
                        l.QuantityToSupply,
                        l.DaysSupply,
                        l.IsSupplied,
                        l.SuppliedAt,
                        l.DispenseId,
                        l.CounselingRecordId,
                        l.LabelPrintedAt,
                        l.Notes))
                    .ToList()))
            .ToList();
    }
}

/// <summary>The discharge board: who is waiting on pharmacy to go home (spec §30).</summary>
public sealed record DischargeBoardQuery(Guid? WardId = null, bool UnreadyOnly = true)
    : IQuery<Result<IReadOnlyList<DischargePlanDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:discharge:read";
}

public sealed class DischargeBoardQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<DischargeBoardQuery, Result<IReadOnlyList<DischargePlanDto>>>
{
    public async Task<Result<IReadOnlyList<DischargePlanDto>>> Handle(
        DischargeBoardQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PharmacyDischargePlans.AsNoTracking().AsQueryable();

        if (request.UnreadyOnly)
            query = query.Where(p => p.Status != DischargeMedicationStatus.Ready);

        var plans = await DischargePlanReader.BuildAsync(dbContext, query, cancellationToken);

        if (request.WardId is { } ward)
            plans = plans.Where(p => p.WardId == ward).ToList();

        // Oldest first: a discharge waiting since the morning round is the one holding a bed.
        return Result.Success<IReadOnlyList<DischargePlanDto>>(plans.OrderBy(p => p.StartedAt).ToList());
    }
}

/// <summary>One patient's take-home plan, for the encounter or the whole patient history (HIS-065).</summary>
public sealed record DischargePlanQuery(Guid? PlanId = null, Guid? EncounterId = null, Guid? PatientId = null)
    : IQuery<Result<IReadOnlyList<DischargePlanDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:discharge:read";
}

public sealed class DischargePlanQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<DischargePlanQuery, Result<IReadOnlyList<DischargePlanDto>>>
{
    public async Task<Result<IReadOnlyList<DischargePlanDto>>> Handle(
        DischargePlanQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PharmacyDischargePlans.AsNoTracking().AsQueryable();

        if (request.PlanId is { } planId)
            query = query.Where(p => p.Id == planId);

        if (request.EncounterId is { } encounterId)
            query = query.Where(p => p.EncounterId == encounterId);

        if (request.PatientId is { } patientId)
            query = query.Where(p => p.PatientId == patientId);

        var plans = await DischargePlanReader.BuildAsync(dbContext, query, cancellationToken);

        return Result.Success<IReadOnlyList<DischargePlanDto>>(
            plans.OrderByDescending(p => p.StartedAt).ToList());
    }
}

// ---- Writes --------------------------------------------------------------------------------------

/// <summary>Puts a medicine on the take-home plan with the quantity and the days it should last.</summary>
public sealed record AddDischargeLineCommand(
    Guid PlanId,
    string MedicationDisplay,
    decimal QuantityToSupply,
    int? DaysSupply = null,
    Guid? MedicationOrderId = null,
    Guid? PharmacyOrderId = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:discharge:record";

    public string EntityName => "PharmacyDischargePlan";

    public string? EntityId => PlanId.ToString();

    public string? Summary => $"Discharge supply: {MedicationDisplay} x{QuantityToSupply}";
}

public sealed class AddDischargeLineCommandValidator : AbstractValidator<AddDischargeLineCommand>
{
    public AddDischargeLineCommandValidator()
    {
        RuleFor(x => x.PlanId).NotEmpty();
        RuleFor(x => x.MedicationDisplay).NotEmpty().MaximumLength(400);
        RuleFor(x => x.QuantityToSupply).GreaterThan(0);
        RuleFor(x => x.DaysSupply).GreaterThan(0).When(x => x.DaysSupply is not null);
    }
}

public sealed class AddDischargeLineCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<AddDischargeLineCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddDischargeLineCommand request, CancellationToken cancellationToken)
    {
        var plan = await dbContext.PharmacyDischargePlans
            .Include(p => p.Lines)
            .FirstOrDefaultAsync(p => p.Id == request.PlanId, cancellationToken);

        if (plan is null)
            return Result.Failure<Guid>(Error.NotFound("Discharge.NotFound", "The discharge plan does not exist."));

        PharmacyDischargeLine line;

        try
        {
            line = plan.AddLine(
                request.MedicationDisplay,
                request.QuantityToSupply,
                request.DaysSupply,
                request.MedicationOrderId,
                request.PharmacyOrderId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Discharge.Invalid", ex.Message));
        }

        // The line carries its own Id, so EF infers Modified unless the DbSet is told.
        dbContext.PharmacyDischargeLines.Add(line);

        plan.Recompute(clock.UtcNow);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(line.Id);
    }
}

/// <summary>Takes a medicine off the plan. Refused once it has been handed over.</summary>
public sealed record RemoveDischargeLineCommand(Guid LineId)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:discharge:record";

    public string EntityName => "PharmacyDischargeLine";

    public string? EntityId => LineId.ToString();

    public string? Summary => "Discharge supply line removed";
}

public sealed class RemoveDischargeLineCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<RemoveDischargeLineCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RemoveDischargeLineCommand request, CancellationToken cancellationToken)
    {
        var line = await dbContext.PharmacyDischargeLines
            .FirstOrDefaultAsync(l => l.Id == request.LineId, cancellationToken);

        if (line is null)
            return Result.Failure<Guid>(Error.NotFound("Discharge.LineNotFound", "The medicine is not on this plan."));

        var plan = await dbContext.PharmacyDischargePlans
            .Include(p => p.Lines)
            .FirstOrDefaultAsync(p => p.Id == line.PharmacyDischargePlanId, cancellationToken);

        if (plan is null)
            return Result.Failure<Guid>(Error.NotFound("Discharge.NotFound", "The discharge plan does not exist."));

        var tracked = plan.Lines.First(l => l.Id == line.Id);

        try
        {
            plan.RemoveLine(tracked);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("Discharge.LineSupplied", ex.Message));
        }

        dbContext.PharmacyDischargeLines.Remove(tracked);

        plan.Recompute(clock.UtcNow);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(plan.Id);
    }
}

/// <summary>
/// Records that a take-home medicine has been supplied — bagged, labelled and, where it was given,
/// counselled. The plan's status follows from the lines, so this is the only way it moves.
/// </summary>
public sealed record SupplyDischargeLineCommand(
    Guid LineId,
    Guid? DispenseId = null,
    Guid? CounselingRecordId = null,
    bool LabelPrinted = false,
    string? Notes = null) : ICommand<Result<DischargeMedicationStatus>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:discharge:record";

    public string EntityName => "PharmacyDischargeLine";

    public string? EntityId => LineId.ToString();

    public string? Summary => "Discharge supply handed over";
}

public sealed class SupplyDischargeLineCommandValidator : AbstractValidator<SupplyDischargeLineCommand>
{
    public SupplyDischargeLineCommandValidator()
    {
        RuleFor(x => x.LineId).NotEmpty();
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

public sealed class SupplyDischargeLineCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<SupplyDischargeLineCommand, Result<DischargeMedicationStatus>>
{
    public async Task<Result<DischargeMedicationStatus>> Handle(
        SupplyDischargeLineCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
        {
            return Result.Failure<DischargeMedicationStatus>(
                Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));
        }

        var line = await dbContext.PharmacyDischargeLines
            .FirstOrDefaultAsync(l => l.Id == request.LineId, cancellationToken);

        if (line is null)
        {
            return Result.Failure<DischargeMedicationStatus>(
                Error.NotFound("Discharge.LineNotFound", "The medicine is not on this plan."));
        }

        var plan = await dbContext.PharmacyDischargePlans
            .Include(p => p.Lines)
            .FirstOrDefaultAsync(p => p.Id == line.PharmacyDischargePlanId, cancellationToken);

        if (plan is null)
        {
            return Result.Failure<DischargeMedicationStatus>(
                Error.NotFound("Discharge.NotFound", "The discharge plan does not exist."));
        }

        if (request.DispenseId is { } dispenseId
            && !await dbContext.Dispenses.AsNoTracking().AnyAsync(d => d.Id == dispenseId, cancellationToken))
        {
            return Result.Failure<DischargeMedicationStatus>(
                Error.NotFound("Discharge.DispenseNotFound", "The dispense does not exist."));
        }

        var tracked = plan.Lines.First(l => l.Id == line.Id);

        tracked.MarkSupplied(userId, clock.UtcNow, request.DispenseId, request.Notes);

        if (request.CounselingRecordId is { } counselingId)
            tracked.RecordCounseling(counselingId);

        if (request.LabelPrinted)
            tracked.RecordLabelPrinted(clock.UtcNow);

        plan.Recompute(clock.UtcNow);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(plan.Status);
    }
}
