using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Handover;

// Nursing shift handover (spec §37). Handover is the moment care is transferred, so the record is
// SBAR -- what nurses are trained to give and to listen for -- and it is acknowledged by the
// incoming nurse rather than merely written.

// --- DTOs -------------------------------------------------------------------

public sealed record NursingHandoverDto(
    Guid Id,
    Guid PatientId,
    Guid? AdmissionId,
    Guid? EncounterId,
    Guid? WardId,
    DateOnly ShiftDate,
    string Shift,
    string Situation,
    string? Background,
    string? Assessment,
    string? Recommendation,
    string? WatchItems,
    Guid OutgoingNurseId,
    string? OutgoingNurseName,
    DateTimeOffset RecordedAt,
    Guid? AcknowledgedBy,
    string? AcknowledgedByName,
    DateTimeOffset? AcknowledgedAt);

/// <summary>
/// One bed on the handover round: who is in it, what the shift needs to watch, and whether the
/// handover has actually been given yet. The safety counts come from live data rather than from
/// what the outgoing nurse remembered to type.
/// </summary>
public sealed record HandoverBoardItemDto(
    Guid PatientId,
    string PatientFirstName,
    string PatientLastName,
    string Mrn,
    Guid AdmissionId,
    Guid WardId,
    string WardName,
    string RoomCode,
    string BedCode,
    DateTimeOffset AdmittedAt,
    string? AdmittingDiagnosis,
    int ActiveAlertCount,
    int ActiveAllergyCount,
    int UnacknowledgedCriticalResultCount,
    int OpenOrderCount,
    int DueMedicationCount,
    NursingHandoverDto? Handover);

// --- Commands ---------------------------------------------------------------

public sealed record RecordNursingHandoverCommand(
    Guid PatientId,
    DateOnly ShiftDate,
    NursingShift Shift,
    string Situation,
    Guid? AdmissionId = null,
    Guid? EncounterId = null,
    Guid? WardId = null,
    string? Background = null,
    string? Assessment = null,
    string? Recommendation = null,
    string? WatchItems = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:handover:write";
}

public sealed record UpdateNursingHandoverCommand(
    Guid Id,
    string Situation,
    string? Background,
    string? Assessment,
    string? Recommendation,
    string? WatchItems) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:handover:write";
}

public sealed record AcknowledgeNursingHandoverCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:handover:write";
}

// --- Queries ----------------------------------------------------------------

public sealed record GetHandoverBoardQuery(Guid? WardId, DateOnly ShiftDate, NursingShift Shift)
    : IQuery<Result<IReadOnlyList<HandoverBoardItemDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:handover:read";
}

public sealed record ListHandoversForPatientQuery(Guid PatientId)
    : IQuery<Result<IReadOnlyList<NursingHandoverDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:handover:read";
}

// --- Validators -------------------------------------------------------------

public sealed class RecordNursingHandoverCommandValidator : AbstractValidator<RecordNursingHandoverCommand>
{
    public RecordNursingHandoverCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.Situation).NotEmpty().MaximumLength(4000);
        RuleFor(x => x.Background).MaximumLength(4000);
        RuleFor(x => x.Assessment).MaximumLength(4000);
        RuleFor(x => x.Recommendation).MaximumLength(4000);
        RuleFor(x => x.WatchItems).MaximumLength(2000);
    }
}

public sealed class UpdateNursingHandoverCommandValidator : AbstractValidator<UpdateNursingHandoverCommand>
{
    public UpdateNursingHandoverCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Situation).NotEmpty().MaximumLength(4000);
        RuleFor(x => x.Background).MaximumLength(4000);
        RuleFor(x => x.Assessment).MaximumLength(4000);
        RuleFor(x => x.Recommendation).MaximumLength(4000);
        RuleFor(x => x.WatchItems).MaximumLength(2000);
    }
}

// --- Handlers ---------------------------------------------------------------

public sealed class RecordNursingHandoverCommandHandler(
    IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordNursingHandoverCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordNursingHandoverCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } nurseId)
            return Result.Failure<Guid>(Error.Unauthorized("Handover.NoUser", "No signed-in user."));

        var handover = NursingHandover.Create(
            request.PatientId,
            request.ShiftDate,
            request.Shift,
            request.Situation,
            nurseId,
            dateTimeProvider.UtcNow,
            request.AdmissionId,
            request.EncounterId,
            request.WardId,
            request.Background,
            request.Assessment,
            request.Recommendation,
            request.WatchItems);

        await unitOfWork.Repository<NursingHandover>().AddAsync(handover, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(handover.Id);
    }
}

public sealed class UpdateNursingHandoverCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateNursingHandoverCommand, Result>
{
    public async Task<Result> Handle(UpdateNursingHandoverCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<NursingHandover>();
        var handover = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (handover is null)
            return Result.Failure(Error.NotFound("Handover.NotFound", "Handover not found."));

        try
        {
            handover.Update(request.Situation, request.Background, request.Assessment, request.Recommendation, request.WatchItems);
        }
        catch (InvalidOperationException exception)
        {
            return Result.Failure(Error.Conflict("Handover.Acknowledged", exception.Message));
        }

        repository.Update(handover);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class AcknowledgeNursingHandoverCommandHandler(
    IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<AcknowledgeNursingHandoverCommand, Result>
{
    public async Task<Result> Handle(AcknowledgeNursingHandoverCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } nurseId)
            return Result.Failure(Error.Unauthorized("Handover.NoUser", "No signed-in user."));

        var repository = unitOfWork.Repository<NursingHandover>();
        var handover = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (handover is null)
            return Result.Failure(Error.NotFound("Handover.NotFound", "Handover not found."));

        try
        {
            handover.Acknowledge(nurseId, dateTimeProvider.UtcNow);
        }
        catch (InvalidOperationException exception)
        {
            return Result.Failure(Error.Conflict("Handover.AlreadyAcknowledged", exception.Message));
        }

        repository.Update(handover);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class ListHandoversForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListHandoversForPatientQuery, Result<IReadOnlyList<NursingHandoverDto>>>
{
    public async Task<Result<IReadOnlyList<NursingHandoverDto>>> Handle(
        ListHandoversForPatientQuery request, CancellationToken cancellationToken)
    {
        var handovers = await dbContext.NursingHandovers.AsNoTracking()
            .Where(handover => handover.PatientId == request.PatientId)
            .ToListAsync(cancellationToken);

        var names = await HandoverProjection.ResolveNamesAsync(dbContext, handovers, cancellationToken);

        var dtos = handovers
            .OrderByDescending(handover => handover.ShiftDate)
            .ThenByDescending(handover => handover.Shift)
            .Select(handover => HandoverProjection.ToDto(handover, names))
            .ToList();

        return Result.Success<IReadOnlyList<NursingHandoverDto>>(dtos);
    }
}

public sealed class GetHandoverBoardQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetHandoverBoardQuery, Result<IReadOnlyList<HandoverBoardItemDto>>>
{
    private static readonly OrderStatus[] OpenOrderStatuses =
    [
        OrderStatus.Draft, OrderStatus.Placed, OrderStatus.Accepted, OrderStatus.Scheduled, OrderStatus.InProgress,
    ];

    public async Task<Result<IReadOnlyList<HandoverBoardItemDto>>> Handle(
        GetHandoverBoardQuery request, CancellationToken cancellationToken)
    {
        var admissionsQuery = dbContext.Admissions.AsNoTracking().Where(a => a.Status == AdmissionStatus.Active);

        if (request.WardId is not null)
            admissionsQuery = admissionsQuery.Where(a => a.WardId == request.WardId);

        var rows = await (
            from admission in admissionsQuery
            join patient in dbContext.Patients.AsNoTracking() on admission.PatientId equals patient.Id
            join ward in dbContext.Wards.AsNoTracking() on admission.WardId equals ward.Id
            join room in dbContext.Rooms.AsNoTracking() on admission.RoomId equals room.Id
            join bed in dbContext.Beds.AsNoTracking() on admission.BedId equals bed.Id
            select new
            {
                AdmissionId = admission.Id,
                PatientId = patient.Id,
                patient.Name.FirstName,
                patient.Name.LastName,
                patient.Mrn,
                WardId = ward.Id,
                WardName = ward.NameEn,
                RoomCode = room.Code,
                BedCode = bed.Code,
                admission.AdmittedAt,
                admission.AdmittingDiagnosisText,
            })
            .ToListAsync(cancellationToken);

        if (rows.Count == 0)
            return Result.Success<IReadOnlyList<HandoverBoardItemDto>>([]);

        var patientIds = rows.Select(row => row.PatientId).Distinct().ToList();

        var alerts = await dbContext.ClinicalAlerts.AsNoTracking()
            .Where(alert => patientIds.Contains(alert.PatientId) && alert.Status == ClinicalAlertStatus.Active)
            .Select(alert => alert.PatientId)
            .ToListAsync(cancellationToken);

        var allergies = await dbContext.Allergies.AsNoTracking()
            .Where(allergy => patientIds.Contains(allergy.PatientId) && allergy.Status == AllergyStatus.Active)
            .Select(allergy => allergy.PatientId)
            .ToListAsync(cancellationToken);

        var criticalResults = await dbContext.LaboratoryResults.AsNoTracking()
            .Where(result => patientIds.Contains(result.PatientId) && result.CriticalFlag && result.CriticalAcknowledgedAt == null)
            .Select(result => result.PatientId)
            .ToListAsync(cancellationToken);

        var openOrders = await dbContext.ClinicalOrders.AsNoTracking()
            .Where(order => patientIds.Contains(order.PatientId) && OpenOrderStatuses.Contains(order.Status))
            .Select(order => order.PatientId)
            .ToListAsync(cancellationToken);

        var activeMedications = await dbContext.MedicationOrders.AsNoTracking()
            .Where(order => patientIds.Contains(order.PatientId) && order.Status == MedicationOrderStatus.Active)
            .Select(order => order.PatientId)
            .ToListAsync(cancellationToken);

        var handovers = await dbContext.NursingHandovers.AsNoTracking()
            .Where(handover =>
                patientIds.Contains(handover.PatientId)
                && handover.ShiftDate == request.ShiftDate
                && handover.Shift == request.Shift)
            .ToListAsync(cancellationToken);

        var names = await HandoverProjection.ResolveNamesAsync(dbContext, handovers, cancellationToken);
        var handoverByPatient = handovers
            .GroupBy(handover => handover.PatientId)
            .ToDictionary(group => group.Key, group => group.OrderByDescending(handover => handover.RecordedAt).First());

        var alertCounts = CountBy(alerts);
        var allergyCounts = CountBy(allergies);
        var criticalCounts = CountBy(criticalResults);
        var openOrderCounts = CountBy(openOrders);
        var medicationCounts = CountBy(activeMedications);

        var items = rows
            .Select(row => new HandoverBoardItemDto(
                row.PatientId,
                row.FirstName,
                row.LastName,
                row.Mrn,
                row.AdmissionId,
                row.WardId,
                row.WardName,
                row.RoomCode,
                row.BedCode,
                row.AdmittedAt,
                row.AdmittingDiagnosisText,
                alertCounts.GetValueOrDefault(row.PatientId),
                allergyCounts.GetValueOrDefault(row.PatientId),
                criticalCounts.GetValueOrDefault(row.PatientId),
                openOrderCounts.GetValueOrDefault(row.PatientId),
                medicationCounts.GetValueOrDefault(row.PatientId),
                handoverByPatient.TryGetValue(row.PatientId, out var handover)
                    ? HandoverProjection.ToDto(handover, names)
                    : null))
            // Beds a nurse must not walk past lead the round.
            .OrderByDescending(item => item.UnacknowledgedCriticalResultCount)
            .ThenByDescending(item => item.ActiveAlertCount)
            .ThenBy(item => item.WardName)
            .ThenBy(item => item.RoomCode)
            .ThenBy(item => item.BedCode)
            .ToList();

        return Result.Success<IReadOnlyList<HandoverBoardItemDto>>(items);
    }

    private static Dictionary<Guid, int> CountBy(List<Guid> ids) =>
        ids.GroupBy(id => id).ToDictionary(group => group.Key, group => group.Count());
}

internal static class HandoverProjection
{
    public static async Task<Dictionary<Guid, string>> ResolveNamesAsync(
        IApplicationDbContext dbContext, List<NursingHandover> handovers, CancellationToken cancellationToken)
    {
        var userIds = handovers
            .Select(handover => handover.OutgoingNurseId)
            .Concat(handovers.Where(handover => handover.AcknowledgedBy is not null).Select(handover => handover.AcknowledgedBy!.Value))
            .Distinct()
            .ToList();

        if (userIds.Count == 0)
            return [];

        return await dbContext.AppUsers.AsNoTracking()
            .Where(user => userIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => $"{user.Name.FirstName} {user.Name.LastName}".Trim(), cancellationToken);
    }

    public static NursingHandoverDto ToDto(NursingHandover handover, Dictionary<Guid, string> names) =>
        new(
            handover.Id,
            handover.PatientId,
            handover.AdmissionId,
            handover.EncounterId,
            handover.WardId,
            handover.ShiftDate,
            handover.Shift.ToString(),
            handover.Situation,
            handover.Background,
            handover.Assessment,
            handover.Recommendation,
            handover.WatchItems,
            handover.OutgoingNurseId,
            names.GetValueOrDefault(handover.OutgoingNurseId),
            handover.RecordedAt,
            handover.AcknowledgedBy,
            handover.AcknowledgedBy is { } acknowledgedBy ? names.GetValueOrDefault(acknowledgedBy) : null,
            handover.AcknowledgedAt);
}
