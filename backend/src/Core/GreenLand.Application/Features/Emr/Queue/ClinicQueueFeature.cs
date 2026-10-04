using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Appointments;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Queue;

public static class QueuePermissions
{
    public const string Read = "emr:queue:read";

    public const string Write = "emr:queue:write";
}

// --- DTOs -----------------------------------------------------------------------------------------

public sealed record ClinicQueueEntryDto(
    Guid Id,
    int TicketNumber,
    string Status,
    string Priority,
    string Source,
    Guid PatientId,
    string PatientName,
    string PatientMrn,
    Guid ProviderId,
    string ProviderName,
    Guid DepartmentItemId,
    string Department,
    Guid? AppointmentId,
    DateTimeOffset? AppointmentStartAt,
    DateTimeOffset ArrivedAt,
    DateTimeOffset? CalledAt,
    int CallCount,
    Guid? RoomItemId,
    string? Room,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    Guid? EncounterId,
    int? Position,
    int WaitingMinutes);

/// <summary>A doctor's queue at a glance: who is in, how many wait, and how long waiting takes today.</summary>
public sealed record ClinicQueueDoctorDto(
    Guid ProviderId,
    string ProviderName,
    int Waiting,
    int Seen,
    int? NowServingTicket,
    string? NowServingRoom,
    int? AverageWaitMinutes,
    int? LongestWaitMinutes);

public sealed record ClinicQueueDto(DateOnly ClinicDate, IReadOnlyList<ClinicQueueEntryDto> Entries, IReadOnlyList<ClinicQueueDoctorDto> Doctors);

public sealed record ClinicQueueTicketDto(Guid Id, int TicketNumber);

/// <summary>Who was just called, for the caller's confirmation.</summary>
public sealed record ClinicQueueCalledDto(Guid Id, int TicketNumber, Guid PatientId, string PatientName, string? Room);

/// <summary>One call on the waiting-room screen. No patient names: the screen faces a public room.</summary>
public sealed record QueueDisplayCallDto(
    Guid Id, int TicketNumber, string ProviderName, string Department, string? DepartmentAr, string? Room, string? RoomAr,
    string Status, DateTimeOffset CalledAt, int CallCount);

public sealed record QueueDisplayDoctorDto(Guid ProviderId, string ProviderName, string Department, string? DepartmentAr, IReadOnlyList<int> NextTickets, int Waiting);

public sealed record QueueDisplayDto(DateTimeOffset ServerTime, IReadOnlyList<QueueDisplayCallDto> Calls, IReadOnlyList<QueueDisplayDoctorDto> Doctors);

// --- requests -------------------------------------------------------------------------------------

public enum ClinicQueueAction
{
    /// <summary>Call (or recall) this patient to a room.</summary>
    Call,

    /// <summary>The patient is with the doctor.</summary>
    Start,

    Complete,
    Skip,
    Requeue,
    Leave,
    SetPriority,
}

/// <summary>A patient without an appointment joins a doctor's queue today.</summary>
public sealed record AddWalkInCommand(Guid PatientId, Guid ProviderId, Guid DepartmentItemId, ClinicQueuePriority Priority = ClinicQueuePriority.Normal)
    : ICommand<Result<ClinicQueueTicketDto>>, IRequirePermission
{
    public string PermissionCode => QueuePermissions.Write;
}

/// <summary>Calls the next patient in a doctor's queue; optionally finishes whoever is with the doctor first.</summary>
public sealed record CallNextPatientCommand(Guid ProviderId, Guid? RoomItemId = null, bool FinishCurrent = false)
    : ICommand<Result<ClinicQueueCalledDto>>, IRequirePermission
{
    public string PermissionCode => QueuePermissions.Write;
}

public sealed record UpdateQueueEntryCommand(
    Guid Id,
    ClinicQueueAction Action,
    Guid? RoomItemId = null,
    Guid? EncounterId = null,
    ClinicQueuePriority? Priority = null) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => QueuePermissions.Write;
}

/// <summary>Today's queue (clinic-local day), optionally for one department or doctor.</summary>
public sealed record GetClinicQueueQuery(Guid? DepartmentItemId = null, Guid? ProviderId = null, bool IncludeFinished = false)
    : IQuery<Result<ClinicQueueDto>>, IRequirePermission
{
    public string PermissionCode => QueuePermissions.Read;
}

public sealed record GetQueueDisplayQuery(Guid? DepartmentItemId = null) : IQuery<Result<QueueDisplayDto>>, IRequirePermission
{
    public string PermissionCode => QueuePermissions.Read;
}

public sealed class AddWalkInCommandValidator : AbstractValidator<AddWalkInCommand>
{
    public AddWalkInCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.ProviderId).NotEmpty();
        RuleFor(x => x.DepartmentItemId).NotEmpty();
        RuleFor(x => x.Priority).IsInEnum();
    }
}

public sealed class UpdateQueueEntryCommandValidator : AbstractValidator<UpdateQueueEntryCommand>
{
    public UpdateQueueEntryCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Action).IsInEnum();
        RuleFor(x => x.Priority).NotNull().IsInEnum().When(x => x.Action == ClinicQueueAction.SetPriority);
        RuleFor(x => x.EncounterId).NotEqual(Guid.Empty).When(x => x.EncounterId.HasValue);
    }
}

// --- shared rules ---------------------------------------------------------------------------------

public static class ClinicQueue
{
    /// <summary>Attempts at taking a ticket when another desk takes the same number at the same moment.</summary>
    public const int TicketAttempts = 3;

    public static readonly Error QueueEmpty = Error.NotFound("ClinicQueue.Empty", "Nobody is waiting for this doctor.");

    public static Error NotFound(Guid id) => Error.NotFound("ClinicQueue.NotFound", $"Queue entry '{id}' was not found.");

    public static Error InvalidStatus(string message) => Error.Conflict("ClinicQueue.InvalidStatus", message);

    /// <summary>
    /// The next ticket for a doctor's day. Appointments checked in before the queue existed carry their
    /// number on the appointment only, so both are counted.
    /// </summary>
    public static async Task<int> NextTicketAsync(
        IApplicationDbContext dbContext, Guid providerId, DateOnly clinicDate, CancellationToken cancellationToken)
    {
        var lastEntry = await dbContext.ClinicQueueEntries.AsNoTracking()
            .Where(e => e.ProviderId == providerId && e.ClinicDate == clinicDate)
            .MaxAsync(e => (int?)e.TicketNumber, cancellationToken);

        var lastAppointment = await dbContext.Appointments.AsNoTracking()
            .Where(a => a.ProviderId == providerId && a.ClinicDate == clinicDate && a.QueueNumber != null)
            .MaxAsync(a => a.QueueNumber, cancellationToken);

        return Math.Max(lastEntry ?? 0, lastAppointment ?? 0) + 1;
    }

    /// <summary>Queue order (priority, due time, ticket), applied in memory: DateTimeOffset ORDER BY does not translate everywhere.</summary>
    public static IEnumerable<ClinicQueueEntry> InQueueOrder(this IEnumerable<ClinicQueueEntry> entries) =>
        entries.OrderBy(e => e.SortKey);

    public static int WaitingMinutes(ClinicQueueEntry entry, DateTimeOffset now) =>
        (int)Math.Max(0, Math.Floor(((entry.CalledAt ?? entry.StartedAt ?? (entry.IsActive ? now : entry.CompletedAt ?? now)) - entry.ArrivedAt).TotalMinutes));
}

// --- handlers -------------------------------------------------------------------------------------

public sealed class AddWalkInCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<AddWalkInCommand, Result<ClinicQueueTicketDto>>
{
    public async Task<Result<ClinicQueueTicketDto>> Handle(AddWalkInCommand request, CancellationToken cancellationToken)
    {
        var patientExists = await dbContext.Patients.AsNoTracking().AnyAsync(p => p.Id == request.PatientId, cancellationToken);
        if (!patientExists)
            return Result.Failure<ClinicQueueTicketDto>(Error.NotFound("Patient.NotFound", "The patient was not found."));

        var providerActive = await dbContext.AppUsers.AsNoTracking().AnyAsync(u => u.Id == request.ProviderId && u.IsActive, cancellationToken);
        if (!providerActive)
            return Result.Failure<ClinicQueueTicketDto>(Error.Validation("ClinicQueue.InvalidProvider", "The doctor is not an active user."));

        var department = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
            dbContext, request.DepartmentItemId, "department", cancellationToken);
        if (department.IsFailure)
            return Result.Failure<ClinicQueueTicketDto>(department.FirstError);

        var now = clock.UtcNow;
        var today = ClinicClock.LocalDate(now);

        var alreadyQueued = (await dbContext.ClinicQueueEntries.AsNoTracking()
                .Where(e => e.ProviderId == request.ProviderId && e.PatientId == request.PatientId && e.ClinicDate == today)
                .ToListAsync(cancellationToken))
            .Any(e => e.IsActive);

        if (alreadyQueued)
            return Result.Failure<ClinicQueueTicketDto>(Error.Conflict(
                "ClinicQueue.AlreadyQueued", "This patient is already in this doctor's queue today."));

        for (var attempt = 1; ; attempt++)
        {
            var ticket = await ClinicQueue.NextTicketAsync(dbContext, request.ProviderId, today, cancellationToken);
            var entry = ClinicQueueEntry.Join(
                today, request.ProviderId, request.DepartmentItemId, department.Value, request.PatientId, ticket, now, request.Priority);

            await unitOfWork.Repository<ClinicQueueEntry>().AddAsync(entry, cancellationToken);

            try
            {
                await unitOfWork.SaveChangesAsync(cancellationToken);
                return Result.Success(new ClinicQueueTicketDto(entry.Id, ticket));
            }
            catch (UniqueConstraintViolationException) when (attempt < ClinicQueue.TicketAttempts)
            {
                dbContext.DetachAllTracked();
            }
        }
    }
}

public sealed class CallNextPatientCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<CallNextPatientCommand, Result<ClinicQueueCalledDto>>
{
    public async Task<Result<ClinicQueueCalledDto>> Handle(CallNextPatientCommand request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var today = ClinicClock.LocalDate(now);

        var queue = await dbContext.ClinicQueueEntries
            .Where(e => e.ProviderId == request.ProviderId && e.ClinicDate == today
                && (e.Status == ClinicQueueStatus.Waiting || e.Status == ClinicQueueStatus.InConsultation))
            .ToListAsync(cancellationToken);

        var next = queue.Where(e => e.Status == ClinicQueueStatus.Waiting).InQueueOrder().FirstOrDefault();

        if (next is null)
            return Result.Failure<ClinicQueueCalledDto>(ClinicQueue.QueueEmpty);

        var room = await QueueRooms.ResolveAsync(dbContext, request.RoomItemId, cancellationToken);
        if (room.IsFailure)
            return Result.Failure<ClinicQueueCalledDto>(room.FirstError);

        var repository = unitOfWork.Repository<ClinicQueueEntry>();

        if (request.FinishCurrent)
        {
            foreach (var current in queue.Where(e => e.Status == ClinicQueueStatus.InConsultation))
            {
                current.Complete(now);
                repository.Update(current);
            }
        }

        next.Call(now, request.RoomItemId, room.Value);
        repository.Update(next);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var name = await dbContext.Patients.AsNoTracking()
            .Where(p => p.Id == next.PatientId)
            .Select(p => new { p.Name.FirstName, p.Name.LastName })
            .FirstAsync(cancellationToken);

        return Result.Success(new ClinicQueueCalledDto(next.Id, next.TicketNumber, next.PatientId, $"{name.FirstName} {name.LastName}".Trim(), next.Room));
    }
}

internal static class QueueRooms
{
    public static async Task<Result<string?>> ResolveAsync(IApplicationDbContext dbContext, Guid? roomItemId, CancellationToken cancellationToken)
    {
        if (roomItemId is not { } id)
            return Result.Success<string?>(null);

        var name = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(dbContext, id, "clinic-room", cancellationToken);
        return name.IsFailure ? Result.Failure<string?>(name.FirstError) : Result.Success<string?>(name.Value);
    }
}

public sealed class UpdateQueueEntryCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<UpdateQueueEntryCommand, Result>
{
    public async Task<Result> Handle(UpdateQueueEntryCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ClinicQueueEntry>();
        var entry = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (entry is null)
            return Result.Failure(ClinicQueue.NotFound(request.Id));

        var now = clock.UtcNow;

        if (request.Action == ClinicQueueAction.Call)
        {
            var room = await QueueRooms.ResolveAsync(dbContext, request.RoomItemId, cancellationToken);
            if (room.IsFailure)
                return Result.Failure(room.FirstError);

            return await ApplyAsync(entry, e => e.Call(now, request.RoomItemId, room.Value), cancellationToken);
        }

        if (request.EncounterId is { } encounterId)
        {
            var belongs = await dbContext.Encounters.AsNoTracking()
                .AnyAsync(e => e.Id == encounterId && e.PatientId == entry.PatientId, cancellationToken);

            if (!belongs)
                return Result.Failure(Error.Validation("ClinicQueue.WrongEncounter", "That visit is not this patient's."));
        }

        return await ApplyAsync(entry, e =>
        {
            switch (request.Action)
            {
                case ClinicQueueAction.Start when e.Status == ClinicQueueStatus.InConsultation && request.EncounterId is { } linked:
                    // Already with the doctor (started from the queue screen); the visit just opened is linked.
                    e.LinkEncounter(linked);
                    break;
                case ClinicQueueAction.Start:
                    e.Start(now, request.EncounterId);
                    break;
                case ClinicQueueAction.Complete:
                    e.Complete(now);
                    break;
                case ClinicQueueAction.Skip:
                    e.Skip();
                    break;
                case ClinicQueueAction.Requeue:
                    e.Requeue();
                    break;
                case ClinicQueueAction.Leave:
                    e.Leave(now);
                    break;
                case ClinicQueueAction.SetPriority:
                    e.SetPriority(request.Priority ?? ClinicQueuePriority.Normal);
                    break;
            }
        }, cancellationToken);
    }

    private async Task<Result> ApplyAsync(ClinicQueueEntry entry, Action<ClinicQueueEntry> change, CancellationToken cancellationToken)
    {
        try
        {
            change(entry);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(ClinicQueue.InvalidStatus(ex.Message));
        }

        unitOfWork.Repository<ClinicQueueEntry>().Update(entry);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed class GetClinicQueueQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<GetClinicQueueQuery, Result<ClinicQueueDto>>
{
    public async Task<Result<ClinicQueueDto>> Handle(GetClinicQueueQuery request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var today = ClinicClock.LocalDate(now);

        var query = dbContext.ClinicQueueEntries.AsNoTracking().Where(e => e.ClinicDate == today);

        if (request.ProviderId is { } providerId)
            query = query.Where(e => e.ProviderId == providerId);

        if (request.DepartmentItemId is { } departmentItemId)
            query = query.Where(e => e.DepartmentItemId == departmentItemId);

        var raw = await query
            .Join(dbContext.Patients.AsNoTracking(), e => e.PatientId, p => p.Id, (e, p) => new { Entry = e, p.Name.FirstName, p.Name.LastName, p.Mrn })
            .Join(dbContext.AppUsers.AsNoTracking(), x => x.Entry.ProviderId, u => u.Id, (x, u) => new
            {
                x.Entry,
                x.FirstName,
                x.LastName,
                x.Mrn,
                ProviderFirst = u.Name.FirstName,
                ProviderLast = u.Name.LastName,
            })
            .ToListAsync(cancellationToken);

        var rows = raw.Select(r => new
        {
            r.Entry,
            Patient = $"{r.FirstName} {r.LastName}".Trim(),
            r.Mrn,
            Provider = $"{r.ProviderFirst} {r.ProviderLast}".Trim(),
        }).ToList();

        // Positions are per doctor: "3rd in line" means for the doctor the patient is waiting for.
        var positions = rows
            .Where(r => r.Entry.Status == ClinicQueueStatus.Waiting)
            .GroupBy(r => r.Entry.ProviderId)
            .SelectMany(g => g.Select(r => r.Entry).InQueueOrder().Select((e, i) => (e.Id, Position: i + 1)))
            .ToDictionary(x => x.Id, x => x.Position);

        var entries = rows
            .Where(r => request.IncludeFinished || r.Entry.IsActive || r.Entry.Status == ClinicQueueStatus.Skipped)
            .OrderBy(r => StatusRank(r.Entry.Status))
            .ThenBy(r => r.Entry.SortKey)
            .Select(r => new ClinicQueueEntryDto(
                r.Entry.Id, r.Entry.TicketNumber, r.Entry.Status.ToString(), r.Entry.Priority.ToString(), r.Entry.Source.ToString(),
                r.Entry.PatientId, r.Patient, r.Mrn, r.Entry.ProviderId, r.Provider, r.Entry.DepartmentItemId, r.Entry.Department,
                r.Entry.AppointmentId, r.Entry.AppointmentStartAt, r.Entry.ArrivedAt, r.Entry.CalledAt, r.Entry.CallCount,
                r.Entry.RoomItemId, r.Entry.Room, r.Entry.StartedAt, r.Entry.CompletedAt, r.Entry.EncounterId,
                positions.TryGetValue(r.Entry.Id, out var position) ? position : null,
                ClinicQueue.WaitingMinutes(r.Entry, now)))
            .ToList();

        var doctors = rows
            .GroupBy(r => new { r.Entry.ProviderId, r.Provider })
            .Select(g =>
            {
                var all = g.Select(r => r.Entry).ToList();
                var serving = all.Where(e => e.Status is ClinicQueueStatus.InConsultation or ClinicQueueStatus.Called)
                    .OrderByDescending(e => e.CalledAt).FirstOrDefault();
                var called = all.Where(e => e.CalledAt is not null).Select(e => ClinicQueue.WaitingMinutes(e, now)).ToList();
                var waiting = all.Where(e => e.Status == ClinicQueueStatus.Waiting).Select(e => ClinicQueue.WaitingMinutes(e, now)).ToList();

                return new ClinicQueueDoctorDto(
                    g.Key.ProviderId, g.Key.Provider, waiting.Count,
                    all.Count(e => e.Status == ClinicQueueStatus.Completed),
                    serving?.TicketNumber, serving?.Room,
                    called.Count == 0 ? null : (int)Math.Round(called.Average()),
                    waiting.Count == 0 ? null : waiting.Max());
            })
            .OrderBy(d => d.ProviderName)
            .ToList();

        return Result.Success(new ClinicQueueDto(today, entries, doctors));
    }

    /// <summary>With the doctor, then called, then waiting, then skipped, then done.</summary>
    private static int StatusRank(ClinicQueueStatus status) => status switch
    {
        ClinicQueueStatus.InConsultation => 0,
        ClinicQueueStatus.Called => 1,
        ClinicQueueStatus.Waiting => 2,
        ClinicQueueStatus.Skipped => 3,
        _ => 4,
    };
}

public sealed class GetQueueDisplayQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<GetQueueDisplayQuery, Result<QueueDisplayDto>>
{
    /// <summary>How many recent calls the screen lists.</summary>
    public const int RecentCalls = 8;

    public async Task<Result<QueueDisplayDto>> Handle(GetQueueDisplayQuery request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var today = ClinicClock.LocalDate(now);

        var query = dbContext.ClinicQueueEntries.AsNoTracking()
            .Where(e => e.ClinicDate == today
                && (e.Status == ClinicQueueStatus.Waiting || e.Status == ClinicQueueStatus.Called || e.Status == ClinicQueueStatus.InConsultation));

        if (request.DepartmentItemId is { } departmentItemId)
            query = query.Where(e => e.DepartmentItemId == departmentItemId);

        var raw = await query
            .Join(dbContext.AppUsers.AsNoTracking(), e => e.ProviderId, u => u.Id,
                (e, u) => new { Entry = e, u.Name.FirstName, u.Name.LastName })
            .ToListAsync(cancellationToken);

        var rows = raw.Select(r => new { r.Entry, Provider = $"{r.FirstName} {r.LastName}".Trim() }).ToList();

        var itemIds = rows.Select(r => r.Entry.DepartmentItemId)
            .Concat(rows.Where(r => r.Entry.RoomItemId.HasValue).Select(r => r.Entry.RoomItemId!.Value))
            .Distinct()
            .ToList();

        var arabic = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.NameAr })
            .ToDictionaryAsync(i => i.Id, i => i.NameAr, cancellationToken);

        string? Ar(Guid? id) => id is { } key && arabic.TryGetValue(key, out var name) ? name : null;

        var calls = rows
            .Where(r => r.Entry.CalledAt is not null && r.Entry.Status != ClinicQueueStatus.Waiting)
            .OrderByDescending(r => r.Entry.CalledAt)
            .Take(RecentCalls)
            .Select(r => new QueueDisplayCallDto(
                r.Entry.Id, r.Entry.TicketNumber, r.Provider, r.Entry.Department, Ar(r.Entry.DepartmentItemId),
                r.Entry.Room, Ar(r.Entry.RoomItemId), r.Entry.Status.ToString(), r.Entry.CalledAt!.Value, r.Entry.CallCount))
            .ToList();

        var doctors = rows
            .GroupBy(r => new { r.Entry.ProviderId, r.Provider })
            .Select(g =>
            {
                var waiting = g.Select(r => r.Entry).Where(e => e.Status == ClinicQueueStatus.Waiting).InQueueOrder().ToList();
                var any = g.First().Entry;
                return new QueueDisplayDoctorDto(
                    g.Key.ProviderId, g.Key.Provider, any.Department, Ar(any.DepartmentItemId),
                    [.. waiting.Take(3).Select(e => e.TicketNumber)], waiting.Count);
            })
            .OrderBy(d => d.ProviderName)
            .ToList();

        return Result.Success(new QueueDisplayDto(now, calls, doctors));
    }
}
