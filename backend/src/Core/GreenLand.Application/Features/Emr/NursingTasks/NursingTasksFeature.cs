using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Application.Features.Workflow.QueueTasks;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Workflow;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.NursingTasks;

public static class NursingTaskPermissions
{
    public const string Read = "emr:nursing-tasks:read";

    public const string Write = "emr:nursing-tasks:write";

    public const string Supervise = "emr:nursing-tasks:supervise";
}

// --- DTOs -----------------------------------------------------------------------------------------

public sealed record NursingTaskDto(
    Guid Id, Guid PatientId, string? PatientName, string? PatientMrn, string? Bed, Guid? TaskTypeItemId, string Title, string? TitleAr,
    string? Instructions, string Priority, DateTimeOffset DueAt, int GraceMinutes, string Status, Guid? AssigneeId, string? AssigneeName,
    bool Overdue, int EscalationLevel, int? RepeatEveryMinutes, DateTimeOffset? RepeatUntil, Guid SeriesId,
    DateTimeOffset? CompletedAt, string? CompletedByName, string? CompletionNote, DateTimeOffset? CancelledAt, string? CancellationReason);

/// <summary>A ward's nursing work: who is in charge, and every open task for the patients in it.</summary>
public sealed record WardNursingWorklistDto(
    Guid WardId, string Ward, string? WardAr, Guid? ChargeNurseId, string? ChargeNurse, DateTimeOffset? ChargeNurseSince,
    IReadOnlyList<NursingTaskDto> Tasks, IReadOnlyList<NursingTaskDto> RecentlyDone);

public sealed record NursingTaskTypeDto(Guid TaskTypeItemId, string Code, string NameEn, string? NameAr, int GraceMinutes, bool IsDefault);

// --- requests -------------------------------------------------------------------------------------

/// <summary>
/// A nursing task on an admitted patient, in the queue of the ward they are on. Optional repetition every
/// N minutes until a time; the first occurrence is due at <paramref name="DueAt"/>.
/// </summary>
public sealed record CreateNursingTaskCommand(
    Guid PatientId, Guid TaskTypeItemId, DateTimeOffset DueAt, WorkflowTaskPriority Priority = WorkflowTaskPriority.Normal,
    string? Instructions = null, int? RepeatEveryMinutes = null, DateTimeOffset? RepeatUntil = null, bool AssignToMe = false)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => NursingTaskPermissions.Write;
}

public sealed record ClaimNursingTaskCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => NursingTaskPermissions.Write;
}

/// <summary>Gives the task to a named nurse (a supervisor's call).</summary>
public sealed record AssignNursingTaskCommand(Guid Id, Guid NurseId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => NursingTaskPermissions.Supervise;
}

/// <summary>Back to the ward's queue.</summary>
public sealed record ReleaseNursingTaskCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => NursingTaskPermissions.Write;
}

public sealed record CompleteNursingTaskCommand(Guid Id, string? Note = null) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => NursingTaskPermissions.Write;
}

/// <summary>Not done, with a coded reason; <paramref name="WholeSeries"/> stops a repeating task altogether.</summary>
public sealed record CancelNursingTaskCommand(Guid Id, Guid ReasonItemId, bool WholeSeries = false) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => NursingTaskPermissions.Write;
}

/// <summary>The signed-in nurse takes charge of the ward (receives its escalations) until someone else does.</summary>
public sealed record TakeWardChargeCommand(Guid WardId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => NursingTaskPermissions.Supervise;
}

public sealed record ReleaseWardChargeCommand(Guid WardId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => NursingTaskPermissions.Supervise;
}

public sealed record SetNursingTaskGraceCommand(Guid TaskTypeItemId, int GraceMinutes) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => NursingTaskPermissions.Supervise;
}

public sealed record ListPatientNursingTasksQuery(Guid PatientId) : IQuery<Result<IReadOnlyList<NursingTaskDto>>>, IRequirePermission
{
    public string PermissionCode => NursingTaskPermissions.Read;
}

public sealed record GetWardNursingWorklistQuery(Guid WardId) : IQuery<Result<WardNursingWorklistDto>>, IRequirePermission
{
    public string PermissionCode => NursingTaskPermissions.Read;
}

public sealed record ListNursingTaskTypesQuery : IQuery<Result<IReadOnlyList<NursingTaskTypeDto>>>, IRequirePermission
{
    public string PermissionCode => NursingTaskPermissions.Read;
}

// --- validators -----------------------------------------------------------------------------------

public sealed class CreateNursingTaskCommandValidator : AbstractValidator<CreateNursingTaskCommand>
{
    public CreateNursingTaskCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.TaskTypeItemId).NotEmpty();
        RuleFor(x => x.Priority).IsInEnum();
        RuleFor(x => x.Instructions).MaximumLength(QueueTask.MaxTextLength);
        RuleFor(x => x.RepeatEveryMinutes).InclusiveBetween(15, 7 * 24 * 60).When(x => x.RepeatEveryMinutes.HasValue)
            .WithMessage("A task repeats every 15 minutes at the most often and every week at the least.");
        RuleFor(x => x.RepeatUntil).NotNull().When(x => x.RepeatEveryMinutes.HasValue)
            .WithMessage("A repeating task needs an end, so it cannot run forever.");
        RuleFor(x => x.RepeatUntil).Null().When(x => !x.RepeatEveryMinutes.HasValue);
        RuleFor(x => x.RepeatUntil).GreaterThan(x => x.DueAt).When(x => x.RepeatUntil.HasValue)
            .WithMessage("The repetition must end after the first occurrence.");
    }
}

public sealed class CompleteNursingTaskCommandValidator : AbstractValidator<CompleteNursingTaskCommand>
{
    public CompleteNursingTaskCommandValidator() => RuleFor(x => x.Note).MaximumLength(QueueTask.MaxTextLength);
}

public sealed class SetNursingTaskGraceCommandValidator : AbstractValidator<SetNursingTaskGraceCommand>
{
    public SetNursingTaskGraceCommandValidator()
    {
        RuleFor(x => x.TaskTypeItemId).NotEmpty();
        RuleFor(x => x.GraceMinutes).InclusiveBetween(0, NursingTaskTypeSetting.MaxGraceMinutes);
    }
}

// --- shared ---------------------------------------------------------------------------------------

/// <summary>
/// Nursing tasks are queue tasks on the shared platform (EMR spec §62): source "emr" / "Patient", queued by
/// ward. The ADT handlers call in here so open work follows a transferred patient and closes on discharge.
/// </summary>
public static class NursingTaskQueue
{
    public const string Module = "emr";
    public const string EntityType = "Patient";
    public const string TypeCatalog = "nursing-task-type";
    public const string CancellationCatalog = "reason-task-cancellation";

    private const string QueuePrefix = "emr:ward:";

    public static string QueueFor(Guid wardId) => $"{QueuePrefix}{wardId}";

    public static Guid? WardOf(string queueKey) =>
        queueKey.StartsWith(QueuePrefix, StringComparison.Ordinal) && Guid.TryParse(queueKey[QueuePrefix.Length..], out var id) ? id : null;

    public static string DeepLink(Guid patientId) => $"/emr/patients/{patientId}?tab=nursingTasks";

    /// <summary>The patient's open nursing work (tracked, for an update in the caller's save).</summary>
    public static Task<List<QueueTask>> OpenForPatientAsync(IApplicationDbContext dbContext, Guid patientId, CancellationToken cancellationToken)
    {
        var id = patientId.ToString();
        return dbContext.QueueTasks
            .Where(t => t.SourceModule == Module && t.SourceEntityType == EntityType && t.SourceEntityId == id
                && (t.Status == QueueTaskStatus.Open || t.Status == QueueTaskStatus.Claimed))
            .ToListAsync(cancellationToken);
    }

    /// <summary>The patient moved ward: their open tasks move to the new ward's queue, in the transfer's own save.</summary>
    public static async Task FollowPatientAsync(
        IApplicationDbContext dbContext, IUnitOfWork unitOfWork, Guid patientId, Guid wardId, CancellationToken cancellationToken)
    {
        var queue = QueueFor(wardId);

        foreach (var task in await OpenForPatientAsync(dbContext, patientId, cancellationToken))
        {
            if (task.QueueKey == queue)
                continue;

            task.MoveToQueue(queue);
            unitOfWork.Repository<QueueTask>().Update(task);
        }
    }

    /// <summary>The patient left (discharged, or the admission was cancelled): their open nursing work is closed.</summary>
    public static async Task CloseForDischargeAsync(
        IApplicationDbContext dbContext, IUnitOfWork unitOfWork, Guid patientId, Guid? byUserId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var open = await OpenForPatientAsync(dbContext, patientId, cancellationToken);

        if (open.Count == 0)
            return;

        var reason = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .Join(dbContext.ClinicalCatalogs.AsNoTracking().Where(c => c.Code == CancellationCatalog), i => i.CatalogId, c => c.Id, (i, c) => i)
            .Where(i => i.Code == "PATIENT-DISCHARGED")
            .Select(i => new { i.Id, i.NameEn })
            .FirstOrDefaultAsync(cancellationToken);

        foreach (var task in open)
        {
            task.Cancel(byUserId ?? Guid.Empty, at, reason?.Id, reason?.NameEn ?? "Patient discharged", wholeSeries: true);
            unitOfWork.Repository<QueueTask>().Update(task);
        }
    }

    /// <summary>Users who may supervise nursing work: escalations go to them when no nurse is in charge.</summary>
    public static Task<List<Guid>> SupervisorsAsync(IApplicationDbContext dbContext, CancellationToken cancellationToken) =>
        dbContext.AppUsers.AsNoTracking()
            .Where(u => u.IsActive && u.Roles.Any(r => r.Permissions.Any(p => p.Code == NursingTaskPermissions.Supervise)))
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);

    internal static async Task<QueueTask?> TaskAsync(IApplicationDbContext dbContext, Guid id, CancellationToken cancellationToken) =>
        await dbContext.QueueTasks.FirstOrDefaultAsync(t => t.Id == id && t.SourceModule == Module && t.SourceEntityType == EntityType, cancellationToken);

    internal static Error NotFound(Guid id) => Error.NotFound("NursingTask.NotFound", $"Nursing task '{id}' was not found.");

    internal static Error InvalidStatus(string message) => Error.Conflict("NursingTask.InvalidStatus", message);

    /// <summary>Maps tasks with their patient, bed, assignee and type names.</summary>
    internal static async Task<List<NursingTaskDto>> MapAsync(
        IApplicationDbContext dbContext, IReadOnlyCollection<QueueTask> tasks, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (tasks.Count == 0)
            return [];

        var patientIds = tasks.Select(t => Guid.TryParse(t.SourceEntityId, out var id) ? id : Guid.Empty).Distinct().ToList();
        var patients = await dbContext.Patients.AsNoTracking()
            .Where(p => patientIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Mrn, p.Name.FirstName, p.Name.LastName })
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        var beds = await dbContext.Admissions.AsNoTracking()
            .Where(a => patientIds.Contains(a.PatientId) && a.Status == AdmissionStatus.Active)
            .Join(dbContext.Beds.AsNoTracking(), a => a.BedId, b => b.Id, (a, b) => new { a.PatientId, b.Code })
            .ToListAsync(cancellationToken);
        var bedOf = beds.GroupBy(b => b.PatientId).ToDictionary(g => g.Key, g => g.First().Code);

        var userIds = tasks.SelectMany(t => new[] { t.AssigneeId, t.CompletedBy }).Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
        var users = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .Select(u => new { u.Id, u.Name.FirstName, u.Name.LastName })
            .ToDictionaryAsync(u => u.Id, u => $"{u.FirstName} {u.LastName}".Trim(), cancellationToken);

        var typeIds = tasks.Where(t => t.TaskTypeItemId.HasValue).Select(t => t.TaskTypeItemId!.Value).Distinct().ToList();
        var arabic = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .Where(i => typeIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.NameAr, cancellationToken);

        return
        [
            .. tasks.Select(t =>
            {
                var patientId = Guid.TryParse(t.SourceEntityId, out var id) ? id : Guid.Empty;
                var patient = patients.GetValueOrDefault(patientId);
                return new NursingTaskDto(
                    t.Id, patientId, patient is null ? null : $"{patient.FirstName} {patient.LastName}".Trim(), patient?.Mrn,
                    bedOf.GetValueOrDefault(patientId), t.TaskTypeItemId, t.Title,
                    t.TaskTypeItemId is { } type ? arabic.GetValueOrDefault(type) : null, t.Instructions, t.Priority.ToString(), t.DueAt,
                    t.GraceMinutes, t.Status.ToString(), t.AssigneeId, t.AssigneeId is { } a ? users.GetValueOrDefault(a) : null,
                    t.IsOverdue(now), t.EscalationLevel, t.RepeatEveryMinutes, t.RepeatUntil, t.SeriesId, t.CompletedAt,
                    t.CompletedBy is { } c ? users.GetValueOrDefault(c) : null, t.CompletionNote, t.CancelledAt, t.CancellationReason);
            }),
        ];
    }
}

// --- handlers: tasks ------------------------------------------------------------------------------

public sealed class CreateNursingTaskCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<CreateNursingTaskCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateNursingTaskCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var now = clock.UtcNow;

        if (request.DueAt < now.AddHours(-24))
            return Result.Failure<Guid>(Error.Validation("NursingTask.DueInThePast", "A task cannot be due more than a day ago."));

        var wardId = await dbContext.Admissions.AsNoTracking()
            .Where(a => a.PatientId == request.PatientId && a.Status == AdmissionStatus.Active)
            .Select(a => (Guid?)a.WardId)
            .FirstOrDefaultAsync(cancellationToken);

        if (wardId is null)
            return Result.Failure<Guid>(Error.Validation(
                "NursingTask.NotAdmitted", "Nursing tasks are kept on a ward's worklist; the patient is not admitted to a ward."));

        var type = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(dbContext, request.TaskTypeItemId, NursingTaskQueue.TypeCatalog, cancellationToken);
        if (type.IsFailure)
            return Result.Failure<Guid>(type.FirstError);

        var grace = await dbContext.NursingTaskTypeSettings.AsNoTracking()
            .Where(s => s.TaskTypeItemId == request.TaskTypeItemId)
            .Select(s => (int?)s.GraceMinutes)
            .FirstOrDefaultAsync(cancellationToken) ?? NursingTaskTypeSetting.DefaultGraceMinutes;

        var task = QueueTask.Create(
            NursingTaskQueue.Module, NursingTaskQueue.EntityType, request.PatientId.ToString(), NursingTaskQueue.QueueFor(wardId.Value),
            type.Value, request.DueAt, grace, request.Priority, request.TaskTypeItemId, request.Instructions,
            request.AssignToMe ? userId : null, request.RepeatEveryMinutes, request.RepeatUntil, NursingTaskQueue.DeepLink(request.PatientId));

        await unitOfWork.Repository<QueueTask>().AddAsync(task, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(task.Id);
    }
}

public sealed class ClaimNursingTaskCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<ClaimNursingTaskCommand, Result>
{
    public async Task<Result> Handle(ClaimNursingTaskCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        if (await NursingTaskQueue.TaskAsync(dbContext, request.Id, cancellationToken) is not { } task)
            return Result.Failure(NursingTaskQueue.NotFound(request.Id));

        if (task.AssigneeId is { } assignee && assignee != userId)
            return Result.Failure(NursingTaskQueue.InvalidStatus("Another nurse has this task. Ask the charge nurse to reassign it."));

        try
        {
            task.Claim(userId, clock.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(NursingTaskQueue.InvalidStatus(ex.Message));
        }

        unitOfWork.Repository<QueueTask>().Update(task);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed class AssignNursingTaskCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<AssignNursingTaskCommand, Result>
{
    public async Task<Result> Handle(AssignNursingTaskCommand request, CancellationToken cancellationToken)
    {
        if (await NursingTaskQueue.TaskAsync(dbContext, request.Id, cancellationToken) is not { } task)
            return Result.Failure(NursingTaskQueue.NotFound(request.Id));

        if (!await dbContext.AppUsers.AsNoTracking().AnyAsync(u => u.Id == request.NurseId && u.IsActive, cancellationToken))
            return Result.Failure(Error.Validation("NursingTask.InvalidNurse", "The nurse is not an active user."));

        try
        {
            task.Assign(request.NurseId, clock.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(NursingTaskQueue.InvalidStatus(ex.Message));
        }

        unitOfWork.Repository<QueueTask>().Update(task);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed class ReleaseNursingTaskCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<ReleaseNursingTaskCommand, Result>
{
    public async Task<Result> Handle(ReleaseNursingTaskCommand request, CancellationToken cancellationToken)
    {
        if (await NursingTaskQueue.TaskAsync(dbContext, request.Id, cancellationToken) is not { } task)
            return Result.Failure(NursingTaskQueue.NotFound(request.Id));

        try
        {
            task.Release();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(NursingTaskQueue.InvalidStatus(ex.Message));
        }

        unitOfWork.Repository<QueueTask>().Update(task);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed class CompleteNursingTaskCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<CompleteNursingTaskCommand, Result>
{
    public async Task<Result> Handle(CompleteNursingTaskCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        if (await NursingTaskQueue.TaskAsync(dbContext, request.Id, cancellationToken) is not { } task)
            return Result.Failure(NursingTaskQueue.NotFound(request.Id));

        QueueTask? next;

        try
        {
            next = task.Complete(userId, clock.UtcNow, request.Note);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(NursingTaskQueue.InvalidStatus(ex.Message));
        }

        unitOfWork.Repository<QueueTask>().Update(task);

        // A repeating task: its next occurrence goes into the same ward queue in the same save.
        if (next is not null)
            await unitOfWork.Repository<QueueTask>().AddAsync(next, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed class CancelNursingTaskCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<CancelNursingTaskCommand, Result>
{
    public async Task<Result> Handle(CancelNursingTaskCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        if (await NursingTaskQueue.TaskAsync(dbContext, request.Id, cancellationToken) is not { } task)
            return Result.Failure(NursingTaskQueue.NotFound(request.Id));

        var reason = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(dbContext, request.ReasonItemId, NursingTaskQueue.CancellationCatalog, cancellationToken);
        if (reason.IsFailure)
            return Result.Failure(reason.FirstError);

        QueueTask? next;

        try
        {
            next = task.Cancel(userId, clock.UtcNow, request.ReasonItemId, reason.Value, request.WholeSeries);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(NursingTaskQueue.InvalidStatus(ex.Message));
        }

        unitOfWork.Repository<QueueTask>().Update(task);

        if (next is not null)
            await unitOfWork.Repository<QueueTask>().AddAsync(next, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// --- handlers: ward charge and settings -----------------------------------------------------------

public sealed class TakeWardChargeCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<TakeWardChargeCommand, Result>
{
    public async Task<Result> Handle(TakeWardChargeCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var ward = await dbContext.Wards.FirstOrDefaultAsync(w => w.Id == request.WardId, cancellationToken);

        if (ward is null)
            return Result.Failure(Error.NotFound("Ward.NotFound", $"Ward '{request.WardId}' was not found."));

        ward.TakeCharge(userId, clock.UtcNow);
        unitOfWork.Repository<Ward>().Update(ward);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed class ReleaseWardChargeCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<ReleaseWardChargeCommand, Result>
{
    public async Task<Result> Handle(ReleaseWardChargeCommand request, CancellationToken cancellationToken)
    {
        var ward = await dbContext.Wards.FirstOrDefaultAsync(w => w.Id == request.WardId, cancellationToken);

        if (ward is null)
            return Result.Failure(Error.NotFound("Ward.NotFound", $"Ward '{request.WardId}' was not found."));

        ward.ClearCharge();
        unitOfWork.Repository<Ward>().Update(ward);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed class SetNursingTaskGraceCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SetNursingTaskGraceCommand, Result>
{
    public async Task<Result> Handle(SetNursingTaskGraceCommand request, CancellationToken cancellationToken)
    {
        var type = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(dbContext, request.TaskTypeItemId, NursingTaskQueue.TypeCatalog, cancellationToken);
        if (type.IsFailure)
            return Result.Failure(type.FirstError);

        var setting = await dbContext.NursingTaskTypeSettings.FirstOrDefaultAsync(s => s.TaskTypeItemId == request.TaskTypeItemId, cancellationToken);

        if (setting is null)
        {
            await unitOfWork.Repository<NursingTaskTypeSetting>().AddAsync(
                NursingTaskTypeSetting.Create(request.TaskTypeItemId, request.GraceMinutes), cancellationToken);
        }
        else
        {
            setting.SetGrace(request.GraceMinutes);
            unitOfWork.Repository<NursingTaskTypeSetting>().Update(setting);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// --- queries --------------------------------------------------------------------------------------

public sealed class ListPatientNursingTasksQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<ListPatientNursingTasksQuery, Result<IReadOnlyList<NursingTaskDto>>>
{
    private const int ClosedShown = 30;

    public async Task<Result<IReadOnlyList<NursingTaskDto>>> Handle(ListPatientNursingTasksQuery request, CancellationToken cancellationToken)
    {
        var id = request.PatientId.ToString();
        var tasks = await dbContext.QueueTasks.AsNoTracking()
            .Where(t => t.SourceModule == NursingTaskQueue.Module && t.SourceEntityType == NursingTaskQueue.EntityType && t.SourceEntityId == id)
            .ToListAsync(cancellationToken);

        // Open work by due time first, then the most recent closed ones (ordered in memory: DateTimeOffset).
        var shown = tasks.Where(t => t.IsOpen).OrderBy(t => t.DueAt)
            .Concat(tasks.Where(t => !t.IsOpen).OrderByDescending(t => t.CompletedAt ?? t.CancelledAt).Take(ClosedShown))
            .ToList();

        return Result.Success<IReadOnlyList<NursingTaskDto>>(await NursingTaskQueue.MapAsync(dbContext, shown, clock.UtcNow, cancellationToken));
    }
}

public sealed class GetWardNursingWorklistQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<GetWardNursingWorklistQuery, Result<WardNursingWorklistDto>>
{
    private static readonly TimeSpan RecentWindow = TimeSpan.FromHours(12);

    public async Task<Result<WardNursingWorklistDto>> Handle(GetWardNursingWorklistQuery request, CancellationToken cancellationToken)
    {
        var ward = await dbContext.Wards.AsNoTracking().FirstOrDefaultAsync(w => w.Id == request.WardId, cancellationToken);

        if (ward is null)
            return Result.Failure<WardNursingWorklistDto>(Error.NotFound("Ward.NotFound", $"Ward '{request.WardId}' was not found."));

        var queue = NursingTaskQueue.QueueFor(ward.Id);
        var now = clock.UtcNow;

        var tasks = await dbContext.QueueTasks.AsNoTracking()
            .Where(t => t.QueueKey == queue)
            .Where(t => t.Status == QueueTaskStatus.Open || t.Status == QueueTaskStatus.Claimed || t.Status == QueueTaskStatus.Completed)
            .ToListAsync(cancellationToken);

        var open = tasks.Where(t => t.IsOpen).OrderByDescending(t => t.EscalationLevel).ThenBy(t => t.DueAt).ToList();
        var done = tasks.Where(t => t.Status == QueueTaskStatus.Completed && t.CompletedAt >= now - RecentWindow)
            .OrderByDescending(t => t.CompletedAt).ToList();

        string? chargeNurse = null;
        if (ward.ChargeNurseId is { } nurseId)
        {
            chargeNurse = await dbContext.AppUsers.AsNoTracking()
                .Where(u => u.Id == nurseId)
                .Select(u => u.Name.FirstName + " " + u.Name.LastName)
                .FirstOrDefaultAsync(cancellationToken);
        }

        return Result.Success(new WardNursingWorklistDto(
            ward.Id, ward.NameEn, ward.NameAr, ward.ChargeNurseId, chargeNurse, ward.ChargeNurseSince,
            await NursingTaskQueue.MapAsync(dbContext, open, now, cancellationToken),
            await NursingTaskQueue.MapAsync(dbContext, done, now, cancellationToken)));
    }
}

public sealed class ListNursingTaskTypesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListNursingTaskTypesQuery, Result<IReadOnlyList<NursingTaskTypeDto>>>
{
    public async Task<Result<IReadOnlyList<NursingTaskTypeDto>>> Handle(ListNursingTaskTypesQuery request, CancellationToken cancellationToken)
    {
        var items = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .Join(dbContext.ClinicalCatalogs.AsNoTracking().Where(c => c.Code == NursingTaskQueue.TypeCatalog), i => i.CatalogId, c => c.Id, (i, c) => i)
            .Where(i => i.IsActive)
            .OrderBy(i => i.DisplayOrder).ThenBy(i => i.NameEn)
            .Select(i => new { i.Id, i.Code, i.NameEn, i.NameAr })
            .ToListAsync(cancellationToken);

        var settings = await dbContext.NursingTaskTypeSettings.AsNoTracking().ToDictionaryAsync(s => s.TaskTypeItemId, s => s.GraceMinutes, cancellationToken);

        return Result.Success<IReadOnlyList<NursingTaskTypeDto>>(
        [
            .. items.Select(i => settings.TryGetValue(i.Id, out var grace)
                ? new NursingTaskTypeDto(i.Id, i.Code, i.NameEn, i.NameAr, grace, false)
                : new NursingTaskTypeDto(i.Id, i.Code, i.NameEn, i.NameAr, NursingTaskTypeSetting.DefaultGraceMinutes, true)),
        ]);
    }
}

// --- escalation -----------------------------------------------------------------------------------

/// <summary>
/// Who hears about a late nursing task. Level 1 (past due): the nurse who has it, or -- when it is still in
/// the ward's queue -- the ward's charge nurse. Level 2 (past due plus the type's grace): the charge nurse.
/// With no nurse in charge of the ward, the people who may supervise nursing work hear instead, so a late
/// task is never escalated to nobody.
/// </summary>
public sealed class NursingTaskEscalationPolicy(IApplicationDbContext dbContext) : IQueueTaskEscalationPolicy
{
    public string SourceModule => NursingTaskQueue.Module;

    public async Task<QueueTaskEscalationMessage?> ResolveAsync(QueueTask task, int level, CancellationToken cancellationToken)
    {
        if (task.SourceEntityType != NursingTaskQueue.EntityType || NursingTaskQueue.WardOf(task.QueueKey) is not { } wardId)
            return null;

        var ward = await dbContext.Wards.AsNoTracking()
            .Where(w => w.Id == wardId)
            .Select(w => new { w.NameEn, w.ChargeNurseId })
            .FirstOrDefaultAsync(cancellationToken);

        List<Guid> recipients = level == 1 && task.AssigneeId is { } assignee
            ? [assignee]
            : ward?.ChargeNurseId is { } chargeNurse
                ? [chargeNurse]
                : await NursingTaskQueue.SupervisorsAsync(dbContext, cancellationToken);

        if (recipients.Count == 0)
            return null;

        var patientId = Guid.TryParse(task.SourceEntityId, out var id) ? id : Guid.Empty;
        var patient = await dbContext.Patients.AsNoTracking()
            .Where(p => p.Id == patientId)
            .Select(p => p.Name.FirstName + " " + p.Name.LastName + " (" + p.Mrn + ")")
            .FirstOrDefaultAsync(cancellationToken) ?? "a patient";

        var title = level == 2 ? $"Nursing task escalated: {task.Title}" : $"Nursing task overdue: {task.Title}";
        var body = $"{patient} on {ward?.NameEn ?? "the ward"} -- due {task.DueAt:yyyy-MM-dd HH:mm} UTC.";
        var keys = new NotificationKeys(
            level == 2 ? "nursingTaskEscalated" : "nursingTaskOverdue",
            "nursingTaskBody",
            Text: new Dictionary<string, string?> { ["task"] = task.Title, ["patient"] = patient, ["ward"] = ward?.NameEn });

        return new QueueTaskEscalationMessage(recipients, title, body, keys, task.DeepLink);
    }
}
