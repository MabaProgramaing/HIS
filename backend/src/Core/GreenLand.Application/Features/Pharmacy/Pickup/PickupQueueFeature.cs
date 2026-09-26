using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Pickup;

// ---- The nine statuses -----------------------------------------------------------------------

/// <summary>
/// The pickup statuses spec §13 names, in the order a patient's supply moves through them
/// (HIS-084). This is a <em>reading</em> of <see cref="PharmacyOrderStatus"/>, not a second state
/// machine: every one of the nine is a status the order already has, so the counter screen and the
/// queue board can never disagree about where an order stands.
/// </summary>
public static class PickupStatuses
{
    public static readonly IReadOnlyList<PharmacyOrderStatus> Ordered =
    [
        PharmacyOrderStatus.Received,
        PharmacyOrderStatus.UnderReview,
        PharmacyOrderStatus.WaitingForClarification,
        PharmacyOrderStatus.ReadyForPreparation,
        PharmacyOrderStatus.Prepared,
        PharmacyOrderStatus.ReadyForPickup,
        PharmacyOrderStatus.PartiallyDispensed,
        PharmacyOrderStatus.Dispensed,
        PharmacyOrderStatus.Cancelled,
    ];

    /// <summary>Whether this status belongs on a pickup queue at all.</summary>
    public static bool IsPickupStatus(PharmacyOrderStatus status) => Ordered.Contains(status);

    /// <summary>
    /// Whether the patient may be called for it. Deliberately narrow: a supply that is still being
    /// prepared is not ready however close it is, and a board that says "ready" early teaches
    /// patients to come to the counter and wait there instead of in their seat.
    /// </summary>
    public static bool IsCollectable(PharmacyOrderStatus status) =>
        status is PharmacyOrderStatus.ReadyForPickup or PharmacyOrderStatus.PartiallyDispensed;
}

// ---- DTOs ------------------------------------------------------------------------------------

/// <summary>
/// One row of the <em>staff</em> pickup queue: everything the counter needs, names included.
/// </summary>
public sealed record PickupQueueItemDto(
    Guid PharmacyOrderId,
    Guid? PickupTicketId,
    string? TicketNumber,
    Guid PatientId,
    string PatientName,
    string? PatientMrn,
    string MedicationDisplay,
    PharmacyOrderStatus Status,
    bool IsCollectable,
    DateTimeOffset? IssuedAt,
    DateTimeOffset? CalledAt,
    DateTimeOffset? CollectedAt,
    int WaitingMinutes,
    Guid? DispenseId,
    string? DispenseNumber,
    bool IsHandedOver,
    bool CounselingRequired,
    bool CounselingRecorded);

/// <summary>
/// One row of the <em>waiting-area</em> board. Ticket and status only -- deliberately no name, no
/// MRN, no medicine (spec §13). A screen in a public room is read by everybody in the room, so the
/// safe shape is the one that cannot leak: this DTO has no field that could identify a patient or
/// their treatment, which is a stronger guarantee than remembering not to bind one.
/// </summary>
public sealed record PickupBoardEntryDto(
    string TicketNumber,
    bool IsReady,
    bool IsCalled,
    DateTimeOffset IssuedAt);

public sealed record PickupBoardDto(
    Guid PharmacyLocationId,
    string LocationName,
    IReadOnlyList<PickupBoardEntryDto> Ready,
    IReadOnlyList<PickupBoardEntryDto> Preparing,
    DateTimeOffset GeneratedAt);

// ---- Queue (staff) ---------------------------------------------------------------------------

public sealed record GetPickupQueueQuery(Guid PharmacyLocationId, bool IncludeCollected = false, int Limit = 200)
    : IQuery<Result<IReadOnlyList<PickupQueueItemDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:pickup:read";
}

public sealed class GetPickupQueueQueryValidator : AbstractValidator<GetPickupQueueQuery>
{
    public GetPickupQueueQueryValidator()
    {
        RuleFor(x => x.PharmacyLocationId).NotEmpty();
        RuleFor(x => x.Limit).InclusiveBetween(1, 500);
    }
}

public sealed class GetPickupQueueQueryHandler(
    IApplicationDbContext dbContext, IDateTimeProvider clock, ICounselingPolicyResolver counselingPolicies)
    : IRequestHandler<GetPickupQueueQuery, Result<IReadOnlyList<PickupQueueItemDto>>>
{
    public async Task<Result<IReadOnlyList<PickupQueueItemDto>>> Handle(
        GetPickupQueueQuery request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        var tickets = await dbContext.PickupTickets.AsNoTracking()
            .Where(t => t.PharmacyLocationId == request.PharmacyLocationId && t.IssuedOn == today)
            .OrderBy(t => t.DailyOrdinal)
            .Take(request.Limit)
            .ToListAsync(cancellationToken);

        if (tickets.Count == 0)
            return Result.Success<IReadOnlyList<PickupQueueItemDto>>([]);

        var orderIds = tickets.Select(t => t.PharmacyOrderId).ToList();

        var orders = await dbContext.PharmacyOrders.AsNoTracking()
            .Where(o => orderIds.Contains(o.Id))
            .Select(o => new
            {
                o.Id,
                o.PatientId,
                o.MedicationDisplay,
                o.Status,
                Patient = dbContext.Patients.Where(p => p.Id == o.PatientId)
                    .Select(p => new { p.Mrn, p.Name.FirstName, p.Name.LastName })
                    .FirstOrDefault(),
                Dispense = dbContext.Dispenses
                    .Where(d => d.PharmacyOrderId == o.Id
                                && (d.Status == DispenseStatus.Finalized || d.Status == DispenseStatus.PartiallyFinalized))
                    .Select(d => new { d.Id, d.Number, d.DeliveredAt })
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var byOrder = orders.ToDictionary(o => o.Id);

        var dispenseIds = orders.Where(o => o.Dispense is not null).Select(o => o.Dispense!.Id).ToList();

        var counseled = await dbContext.CounselingRecords.AsNoTracking()
            .Where(c => dispenseIds.Contains(c.DispenseId))
            .Select(c => c.DispenseId)
            .ToListAsync(cancellationToken);

        var counseledSet = counseled.ToHashSet();

        var requirements = await CounselingRequirement.ForDispensesAsync(
            dbContext, counselingPolicies, dispenseIds, cancellationToken);

        var rows = new List<PickupQueueItemDto>(tickets.Count);

        foreach (var ticket in tickets)
        {
            if (!byOrder.TryGetValue(ticket.PharmacyOrderId, out var order))
                continue;

            var handedOver = order.Dispense?.DeliveredAt is not null;

            if (handedOver && !request.IncludeCollected)
                continue;

            rows.Add(new PickupQueueItemDto(
                order.Id,
                ticket.Id,
                ticket.TicketNumber,
                order.PatientId,
                order.Patient is null ? string.Empty : $"{order.Patient.FirstName} {order.Patient.LastName}",
                order.Patient?.Mrn,
                order.MedicationDisplay,
                order.Status,
                PickupStatuses.IsCollectable(order.Status),
                ticket.IssuedAt,
                ticket.CalledAt,
                ticket.CollectedAt,
                (int)Math.Max(0, Math.Floor((now - ticket.IssuedAt).TotalMinutes)),
                order.Dispense?.Id,
                order.Dispense?.Number,
                handedOver,
                order.Dispense is not null && requirements.GetValueOrDefault(order.Dispense.Id),
                order.Dispense is not null && counseledSet.Contains(order.Dispense.Id)));
        }

        return Result.Success<IReadOnlyList<PickupQueueItemDto>>(rows);
    }
}

// ---- Board (waiting area) --------------------------------------------------------------------

/// <summary>
/// The waiting-area screen (spec §13). Its own query rather than a projection of the staff queue,
/// so the shape that reaches a public display is written down in one place and reviewed as such.
/// </summary>
public sealed record GetPickupBoardQuery(Guid PharmacyLocationId, int Limit = 40)
    : IQuery<Result<PickupBoardDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:pickup:board";
}

public sealed class GetPickupBoardQueryValidator : AbstractValidator<GetPickupBoardQuery>
{
    public GetPickupBoardQueryValidator()
    {
        RuleFor(x => x.PharmacyLocationId).NotEmpty();
        RuleFor(x => x.Limit).InclusiveBetween(1, 200);
    }
}

public sealed class GetPickupBoardQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<GetPickupBoardQuery, Result<PickupBoardDto>>
{
    public async Task<Result<PickupBoardDto>> Handle(GetPickupBoardQuery request, CancellationToken cancellationToken)
    {
        var location = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.Id == request.PharmacyLocationId)
            .Select(l => new { l.NameEn })
            .FirstOrDefaultAsync(cancellationToken);

        if (location is null)
            return Result.Failure<PickupBoardDto>(Error.NotFound("PharmacyLocation.NotFound", "The requested pharmacy location does not exist."));

        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        // Only the ticket, the status of the order behind it and the two timestamps the screen
        // needs. Nothing identifying is read, so nothing identifying can be projected by mistake.
        var rows = await dbContext.PickupTickets.AsNoTracking()
            .Where(t => t.PharmacyLocationId == request.PharmacyLocationId && t.IssuedOn == today && t.CollectedAt == null)
            .OrderBy(t => t.DailyOrdinal)
            .Take(request.Limit)
            .Select(t => new
            {
                t.TicketNumber,
                t.IssuedAt,
                t.CalledAt,
                Status = dbContext.PharmacyOrders.Where(o => o.Id == t.PharmacyOrderId).Select(o => o.Status).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var entries = rows
            .Where(r => PickupStatuses.IsPickupStatus(r.Status) && r.Status != PharmacyOrderStatus.Cancelled)
            .Select(r => new
            {
                Entry = new PickupBoardEntryDto(r.TicketNumber, PickupStatuses.IsCollectable(r.Status), r.CalledAt is not null, r.IssuedAt),
                IsReady = PickupStatuses.IsCollectable(r.Status),
            })
            .ToList();

        return Result.Success(new PickupBoardDto(
            request.PharmacyLocationId,
            location.NameEn,
            entries.Where(e => e.IsReady).Select(e => e.Entry).ToList(),
            entries.Where(e => !e.IsReady).Select(e => e.Entry).ToList(),
            now));
    }
}

// ---- Issue and call --------------------------------------------------------------------------

/// <summary>
/// Gives an order a ticket. Idempotent on the order: asking twice returns the number the patient is
/// already holding rather than issuing a second one, because a patient with two numbers is a patient
/// who will miss one of them.
/// </summary>
public sealed record IssuePickupTicketCommand(Guid PharmacyOrderId)
    : ICommand<Result<string>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:pickup:manage";

    public string EntityName => "PickupTicket";

    public string? EntityId => PharmacyOrderId.ToString();
}

public sealed class IssuePickupTicketCommandValidator : AbstractValidator<IssuePickupTicketCommand>
{
    public IssuePickupTicketCommandValidator() => RuleFor(x => x.PharmacyOrderId).NotEmpty();
}

public sealed class IssuePickupTicketCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<IssuePickupTicketCommand, Result<string>>
{
    public async Task<Result<string>> Handle(IssuePickupTicketCommand request, CancellationToken cancellationToken)
    {
        var order = await dbContext.PharmacyOrders.AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == request.PharmacyOrderId && o.IsCurrentVersion, cancellationToken);

        if (order is null)
        {
            return Result.Failure<string>(Error.NotFound(
                "PharmacyOrder.NotFound", "The requested pharmacy order does not exist, or is not the current version."));
        }

        var existing = await dbContext.PickupTickets.AsNoTracking()
            .FirstOrDefaultAsync(t => t.PharmacyOrderId == order.Id, cancellationToken);

        if (existing is not null)
            return Result.Success(existing.TicketNumber);

        if (order.PharmacyLocationId is not { } locationId)
        {
            return Result.Failure<string>(Error.Conflict(
                "PickupTicket.NoLocation", "Route this order to a pharmacy location before issuing a ticket."));
        }

        var locationCode = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.Id == locationId)
            .Select(l => l.Code)
            .FirstOrDefaultAsync(cancellationToken);

        if (locationCode is null)
            return Result.Failure<string>(Error.NotFound("PharmacyLocation.NotFound", "The order's pharmacy location does not exist."));

        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        var lastOrdinal = await dbContext.PickupTickets.AsNoTracking()
            .Where(t => t.PharmacyLocationId == locationId && t.IssuedOn == today)
            .Select(t => (int?)t.DailyOrdinal)
            .MaxAsync(cancellationToken) ?? 0;

        var ticket = PickupTicket.Issue(order.Id, locationId, locationCode, lastOrdinal + 1, now);
        dbContext.PickupTickets.Add(ticket);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(ticket.TicketNumber);
    }
}

/// <summary>Calls a number to the counter, which is what the board highlights.</summary>
public sealed record CallPickupTicketCommand(Guid PickupTicketId)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:pickup:manage";

    public string EntityName => "PickupTicket";

    public string? EntityId => PickupTicketId.ToString();
}

public sealed class CallPickupTicketCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<CallPickupTicketCommand, Result>
{
    public async Task<Result> Handle(CallPickupTicketCommand request, CancellationToken cancellationToken)
    {
        var ticket = await dbContext.PickupTickets.FirstOrDefaultAsync(t => t.Id == request.PickupTicketId, cancellationToken);

        if (ticket is null)
            return Result.Failure(Error.NotFound("PickupTicket.NotFound", "The requested ticket does not exist."));

        ticket.Call(clock.UtcNow);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
