using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.PregnancyRecords;

// The labour and delivery workspace (spec §67 remainder): the partograph rows, how the labour
// ended, and each newborn as structured data. The pregnancy episode itself stays on
// PregnancyRecord; recording a delivery is the one place that concludes it automatically.

public sealed record LaborObservationDto(
    Guid Id,
    DateTimeOffset ObservedAt,
    int? CervicalDilationCm,
    int? DescentFifthsPalpable,
    int? FetalHeartRate,
    int? ContractionsPerTenMinutes,
    int? ContractionDurationSeconds,
    string? Liquor,
    int? MouldingGrade,
    int? MaternalPulse,
    int? MaternalSystolicBp,
    int? MaternalDiastolicBp,
    decimal? MaternalTemperatureCelsius,
    string? Notes,
    string? RecordedByName);

public sealed record NewbornDto(
    Guid Id,
    int BirthOrder,
    string Sex,
    string Outcome,
    int? BirthWeightGrams,
    int? ApgarAt1Minute,
    int? ApgarAt5Minutes,
    int? ApgarAt10Minutes,
    bool ResuscitationRequired,
    Guid? NewbornPatientId,
    string? Notes);

public sealed record DeliveryDto(
    Guid Id,
    DateTimeOffset DeliveredAt,
    string Mode,
    string Perineum,
    bool? PlacentaComplete,
    int? EstimatedBloodLossMl,
    string? AttendedByName,
    string? Notes,
    IReadOnlyList<NewbornDto> Newborns);

public sealed record LaborEpisodeDto(
    Guid Id,
    Guid PregnancyRecordId,
    DateTimeOffset StartedAt,
    DateTimeOffset? MembranesRupturedAt,
    string Status,
    string? CancelledReason,
    IReadOnlyList<LaborObservationDto> Observations,
    DeliveryDto? Delivery);

public sealed record NewbornInput(
    NewbornSex Sex,
    BirthOutcome Outcome,
    int? BirthWeightGrams,
    int? ApgarAt1Minute,
    int? ApgarAt5Minutes,
    int? ApgarAt10Minutes,
    bool ResuscitationRequired,
    string? Notes);

public sealed record StartLaborCommand(Guid PregnancyRecordId, DateTimeOffset? StartedAt, DateTimeOffset? MembranesRupturedAt)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:pregnancy:write";
}

public sealed record RecordLaborObservationCommand(
    Guid LaborRecordId,
    DateTimeOffset? ObservedAt,
    int? CervicalDilationCm,
    int? DescentFifthsPalpable,
    int? FetalHeartRate,
    int? ContractionsPerTenMinutes,
    int? ContractionDurationSeconds,
    LiquorState? Liquor,
    int? MouldingGrade,
    int? MaternalPulse,
    int? MaternalSystolicBp,
    int? MaternalDiastolicBp,
    decimal? MaternalTemperatureCelsius,
    string? Notes) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:pregnancy:write";
}

public sealed record RecordMembraneRuptureCommand(Guid LaborRecordId, DateTimeOffset? RupturedAt)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:pregnancy:write";
}

public sealed record CancelLaborCommand(Guid LaborRecordId, string Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:pregnancy:write";
}

public sealed record RecordDeliveryCommand(
    Guid LaborRecordId,
    DateTimeOffset? DeliveredAt,
    DeliveryMode Mode,
    PerineumOutcome Perineum,
    bool? PlacentaComplete,
    int? EstimatedBloodLossMl,
    string? Notes,
    IReadOnlyList<NewbornInput> Newborns) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:pregnancy:write";
}

public sealed record GetLaborWorkspaceQuery(Guid PatientId)
    : IQuery<Result<IReadOnlyList<LaborEpisodeDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:pregnancy:read";
}

public sealed class CancelLaborCommandValidator : AbstractValidator<CancelLaborCommand>
{
    public CancelLaborCommandValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
    }
}

public sealed class RecordDeliveryCommandValidator : AbstractValidator<RecordDeliveryCommand>
{
    public RecordDeliveryCommandValidator()
    {
        RuleFor(x => x.Newborns).NotEmpty().WithMessage("A delivery records at least one newborn.");
        RuleFor(x => x.Mode).IsInEnum();
        RuleFor(x => x.Perineum).IsInEnum();
        RuleFor(x => x.Notes).MaximumLength(4000);
        RuleForEach(x => x.Newborns).ChildRules(newborn =>
        {
            newborn.RuleFor(n => n.Sex).IsInEnum();
            newborn.RuleFor(n => n.Outcome).IsInEnum();
            newborn.RuleFor(n => n.Notes).MaximumLength(2000);
        });
    }
}

public sealed class StartLaborCommandHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<StartLaborCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(StartLaborCommand request, CancellationToken cancellationToken)
    {
        var pregnancy = await dbContext.PregnancyRecords.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.PregnancyRecordId, cancellationToken);

        if (pregnancy is null)
            return Result.Failure<Guid>(Error.NotFound("Labor.PregnancyNotFound", "The pregnancy record was not found."));

        if (pregnancy.Status != PregnancyStatus.Active)
            return Result.Failure<Guid>(Error.Conflict("Labor.PregnancyConcluded", "Labour can only start under an active pregnancy."));

        var activeExists = await dbContext.LaborRecords.AsNoTracking()
            .AnyAsync(l => l.PregnancyRecordId == request.PregnancyRecordId && l.Status == LaborStatus.Active, cancellationToken);

        if (activeExists)
            return Result.Failure<Guid>(Error.Conflict("Labor.AlreadyActive", "This pregnancy already has an active labour record."));

        LaborRecord labor;

        try
        {
            labor = LaborRecord.Create(
                request.PregnancyRecordId,
                pregnancy.PatientId,
                request.StartedAt ?? dateTimeProvider.UtcNow,
                request.MembranesRupturedAt);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Labor.Invalid", ex.Message));
        }

        dbContext.LaborRecords.Add(labor);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(labor.Id);
    }
}

public sealed class RecordLaborObservationCommandHandler(
    IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordLaborObservationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordLaborObservationCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Unauthorized("Labor.NoUser", "No signed-in user."));

        var labor = await dbContext.LaborRecords.AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == request.LaborRecordId, cancellationToken);

        if (labor is null)
            return Result.Failure<Guid>(Error.NotFound("Labor.NotFound", "The labour record was not found."));

        if (labor.Status != LaborStatus.Active)
            return Result.Failure<Guid>(Error.Conflict("Labor.NotActive", $"This labour record is already {labor.Status}."));

        LaborObservation observation;

        try
        {
            observation = LaborObservation.Create(
                labor.Id,
                labor.PatientId,
                request.ObservedAt ?? dateTimeProvider.UtcNow,
                userId,
                request.CervicalDilationCm,
                request.DescentFifthsPalpable,
                request.FetalHeartRate,
                request.ContractionsPerTenMinutes,
                request.ContractionDurationSeconds,
                request.Liquor,
                request.MouldingGrade,
                request.MaternalPulse,
                request.MaternalSystolicBp,
                request.MaternalDiastolicBp,
                request.MaternalTemperatureCelsius,
                request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Labor.InvalidObservation", ex.Message));
        }

        dbContext.LaborObservations.Add(observation);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(observation.Id);
    }
}

public sealed class RecordMembraneRuptureCommandHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordMembraneRuptureCommand, Result>
{
    public async Task<Result> Handle(RecordMembraneRuptureCommand request, CancellationToken cancellationToken)
    {
        var labor = await dbContext.LaborRecords
            .FirstOrDefaultAsync(l => l.Id == request.LaborRecordId, cancellationToken);

        if (labor is null)
            return Result.Failure(Error.NotFound("Labor.NotFound", "The labour record was not found."));

        try
        {
            labor.RecordMembraneRupture(request.RupturedAt ?? dateTimeProvider.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Labor.Rupture", ex.Message));
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class CancelLaborCommandHandler(IApplicationDbContext dbContext)
    : IRequestHandler<CancelLaborCommand, Result>
{
    public async Task<Result> Handle(CancelLaborCommand request, CancellationToken cancellationToken)
    {
        var labor = await dbContext.LaborRecords
            .FirstOrDefaultAsync(l => l.Id == request.LaborRecordId, cancellationToken);

        if (labor is null)
            return Result.Failure(Error.NotFound("Labor.NotFound", "The labour record was not found."));

        try
        {
            labor.Cancel(request.Reason);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Result.Failure(Error.Conflict("Labor.Cancel", ex.Message));
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class RecordDeliveryCommandHandler(
    IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordDeliveryCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordDeliveryCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Unauthorized("Labor.NoUser", "No signed-in user."));

        var labor = await dbContext.LaborRecords
            .FirstOrDefaultAsync(l => l.Id == request.LaborRecordId, cancellationToken);

        if (labor is null)
            return Result.Failure<Guid>(Error.NotFound("Labor.NotFound", "The labour record was not found."));

        if (labor.Status != LaborStatus.Active)
            return Result.Failure<Guid>(Error.Conflict("Labor.NotActive", $"This labour record is already {labor.Status}."));

        var pregnancy = await dbContext.PregnancyRecords
            .FirstOrDefaultAsync(p => p.Id == labor.PregnancyRecordId, cancellationToken);

        if (pregnancy is null)
            return Result.Failure<Guid>(Error.NotFound("Labor.PregnancyNotFound", "The pregnancy record was not found."));

        var deliveredAt = request.DeliveredAt ?? dateTimeProvider.UtcNow;
        DeliveryRecord delivery;

        try
        {
            delivery = DeliveryRecord.Create(
                labor.Id,
                labor.PregnancyRecordId,
                labor.PatientId,
                deliveredAt,
                request.Mode,
                request.Perineum,
                userId,
                request.PlacentaComplete,
                request.EstimatedBloodLossMl,
                request.Notes);

            foreach (var newborn in request.Newborns)
            {
                delivery.AddNewborn(
                    newborn.Sex,
                    newborn.Outcome,
                    newborn.BirthWeightGrams,
                    newborn.ApgarAt1Minute,
                    newborn.ApgarAt5Minutes,
                    newborn.ApgarAt10Minutes,
                    newborn.ResuscitationRequired,
                    newborn.Notes);
            }

            labor.MarkDelivered();

            var liveBirths = request.Newborns.Count(n => n.Outcome == BirthOutcome.LiveBirth);
            var stillbirths = request.Newborns.Count - liveBirths;
            var outcome = $"{request.Mode} delivery: {liveBirths} live birth(s)"
                + (stillbirths > 0 ? $", {stillbirths} stillbirth(s)" : string.Empty);

            if (pregnancy.Status == PregnancyStatus.Active)
                pregnancy.Conclude(PregnancyStatus.Delivered, DateOnly.FromDateTime(deliveredAt.UtcDateTime), outcome);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Result.Failure<Guid>(Error.Validation("Labor.InvalidDelivery", ex.Message));
        }

        dbContext.DeliveryRecords.Add(delivery);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(delivery.Id);
    }
}

public sealed class GetLaborWorkspaceQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetLaborWorkspaceQuery, Result<IReadOnlyList<LaborEpisodeDto>>>
{
    public async Task<Result<IReadOnlyList<LaborEpisodeDto>>> Handle(GetLaborWorkspaceQuery request, CancellationToken cancellationToken)
    {
        var labors = await dbContext.LaborRecords.AsNoTracking()
            .Where(l => l.PatientId == request.PatientId)
            .ToListAsync(cancellationToken);

        if (labors.Count == 0)
            return Result.Success<IReadOnlyList<LaborEpisodeDto>>([]);

        var laborIds = labors.Select(l => l.Id).ToList();

        var observations = await dbContext.LaborObservations.AsNoTracking()
            .Where(o => laborIds.Contains(o.LaborRecordId))
            .ToListAsync(cancellationToken);

        var deliveries = await dbContext.DeliveryRecords.AsNoTracking()
            .Where(d => laborIds.Contains(d.LaborRecordId))
            .ToListAsync(cancellationToken);

        var deliveryIds = deliveries.Select(d => d.Id).ToList();
        var newborns = await dbContext.NewbornRecords.AsNoTracking()
            .Where(n => deliveryIds.Contains(n.DeliveryRecordId))
            .ToListAsync(cancellationToken);

        var userIds = observations.Select(o => o.RecordedBy)
            .Concat(deliveries.Select(d => d.AttendedBy))
            .Distinct()
            .ToList();
        var users = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => $"{u.Name.FirstName} {u.Name.LastName}".Trim(), cancellationToken);

        var episodes = labors
            .OrderByDescending(l => l.StartedAt)
            .Select(labor =>
            {
                var delivery = deliveries.FirstOrDefault(d => d.LaborRecordId == labor.Id);

                return new LaborEpisodeDto(
                    labor.Id,
                    labor.PregnancyRecordId,
                    labor.StartedAt,
                    labor.MembranesRupturedAt,
                    labor.Status.ToString(),
                    labor.CancelledReason,
                    observations
                        .Where(o => o.LaborRecordId == labor.Id)
                        .OrderBy(o => o.ObservedAt)
                        .Select(o => new LaborObservationDto(
                            o.Id,
                            o.ObservedAt,
                            o.CervicalDilationCm,
                            o.DescentFifthsPalpable,
                            o.FetalHeartRate,
                            o.ContractionsPerTenMinutes,
                            o.ContractionDurationSeconds,
                            o.Liquor?.ToString(),
                            o.MouldingGrade,
                            o.MaternalPulse,
                            o.MaternalSystolicBp,
                            o.MaternalDiastolicBp,
                            o.MaternalTemperatureCelsius,
                            o.Notes,
                            users.GetValueOrDefault(o.RecordedBy)))
                        .ToList(),
                    delivery is null
                        ? null
                        : new DeliveryDto(
                            delivery.Id,
                            delivery.DeliveredAt,
                            delivery.Mode.ToString(),
                            delivery.Perineum.ToString(),
                            delivery.PlacentaComplete,
                            delivery.EstimatedBloodLossMl,
                            users.GetValueOrDefault(delivery.AttendedBy),
                            delivery.Notes,
                            newborns
                                .Where(n => n.DeliveryRecordId == delivery.Id)
                                .OrderBy(n => n.BirthOrder)
                                .Select(n => new NewbornDto(
                                    n.Id,
                                    n.BirthOrder,
                                    n.Sex.ToString(),
                                    n.Outcome.ToString(),
                                    n.BirthWeightGrams,
                                    n.ApgarAt1Minute,
                                    n.ApgarAt5Minutes,
                                    n.ApgarAt10Minutes,
                                    n.ResuscitationRequired,
                                    n.NewbornPatientId,
                                    n.Notes))
                                .ToList()));
            })
            .ToList();

        return Result.Success<IReadOnlyList<LaborEpisodeDto>>(episodes);
    }
}
