using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Application.Features.Hr.Facilities;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Appointments.Commands;

public sealed record CreateClinicScheduleCommand(
    Guid ProviderId,
    Guid DepartmentItemId,
    DayOfWeek DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    int SlotMinutes,
    string? TimeZoneId = null,
    DateOnly? EffectiveFrom = null,
    DateOnly? EffectiveTo = null) : ICommand<Result<Guid>>, IRequirePermission, IClinicScheduleHours
{
    public string PermissionCode => AppointmentPermissions.ManageSchedules;
}

public sealed record UpdateClinicScheduleCommand(
    Guid Id,
    Guid DepartmentItemId,
    DayOfWeek DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    int SlotMinutes,
    string? TimeZoneId = null,
    DateOnly? EffectiveFrom = null,
    DateOnly? EffectiveTo = null) : ICommand<Result>, IRequirePermission, IClinicScheduleHours
{
    public string PermissionCode => AppointmentPermissions.ManageSchedules;
}

public sealed record SetClinicScheduleActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => AppointmentPermissions.ManageSchedules;
}

/// <summary>The hours a create or update command states; validated once for both.</summary>
public interface IClinicScheduleHours
{
    Guid DepartmentItemId { get; }

    DayOfWeek DayOfWeek { get; }

    TimeOnly StartTime { get; }

    TimeOnly EndTime { get; }

    int SlotMinutes { get; }

    string? TimeZoneId { get; }

    DateOnly? EffectiveFrom { get; }

    DateOnly? EffectiveTo { get; }
}

public sealed class ClinicScheduleHoursValidator : AbstractValidator<IClinicScheduleHours>
{
    public ClinicScheduleHoursValidator()
    {
        RuleFor(x => x.DepartmentItemId).NotEmpty();
        RuleFor(x => x.DayOfWeek).IsInEnum();
        RuleFor(x => x.SlotMinutes).InclusiveBetween(ClinicSchedule.MinSlotMinutes, ClinicSchedule.MaxSlotMinutes);
        RuleFor(x => x.TimeZoneId).Must(FacilityTimeZone.IsResolvable).WithMessage(FacilityTimeZone.Message);
        RuleFor(x => x.EndTime).GreaterThan(x => x.StartTime).WithMessage("The session must end after it starts.");
        RuleFor(x => x.SlotMinutes)
            .Must((x, slot) => (x.EndTime - x.StartTime).TotalMinutes >= slot)
            .When(x => x.EndTime > x.StartTime)
            .WithMessage("The session is shorter than one slot.");
        RuleFor(x => x.EffectiveTo)
            .GreaterThanOrEqualTo(x => x.EffectiveFrom)
            .When(x => x.EffectiveFrom.HasValue && x.EffectiveTo.HasValue)
            .WithMessage("The session cannot end before it begins.");
    }
}

internal static class ClinicScheduleRules
{
    /// <summary>
    /// Another active session of the same provider that sees patients at the same weekday hours during an
    /// overlapping stretch of dates. Two such sessions would offer the same minutes twice.
    /// </summary>
    public static async Task<bool> OverlapsAsync(
        IApplicationDbContext dbContext,
        Guid providerId,
        Guid? excludeId,
        DayOfWeek day,
        TimeOnly start,
        TimeOnly end,
        DateOnly? from,
        DateOnly? to,
        CancellationToken cancellationToken)
    {
        var sameDay = await dbContext.ClinicSchedules.AsNoTracking()
            .Where(s => s.ProviderId == providerId && s.IsActive && s.DayOfWeek == day && s.Id != excludeId)
            .ToListAsync(cancellationToken);

        return sameDay.Any(s =>
            s.OverlapsHours(day, start, end)
            && (s.EffectiveTo is null || from is null || s.EffectiveTo >= from)
            && (to is null || s.EffectiveFrom is null || to >= s.EffectiveFrom));
    }

    public static readonly Error Overlap = Error.Conflict(
        "ClinicSchedule.Overlap",
        "This provider already has a clinic session at those hours on that day.");
}

public sealed class CreateClinicScheduleCommandValidator : AbstractValidator<CreateClinicScheduleCommand>
{
    public CreateClinicScheduleCommandValidator()
    {
        RuleFor(x => x.ProviderId).NotEmpty();
        Include(new ClinicScheduleHoursValidator());
    }
}

public sealed class UpdateClinicScheduleCommandValidator : AbstractValidator<UpdateClinicScheduleCommand>
{
    public UpdateClinicScheduleCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        Include(new ClinicScheduleHoursValidator());
    }
}

public sealed class CreateClinicScheduleCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateClinicScheduleCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateClinicScheduleCommand request, CancellationToken cancellationToken)
    {
        var providerActive = await dbContext.AppUsers.AsNoTracking()
            .AnyAsync(u => u.Id == request.ProviderId && u.IsActive, cancellationToken);

        if (!providerActive)
            return Result.Failure<Guid>(Error.Validation("ClinicSchedule.InvalidProvider", "The provider is not an active user."));

        var department = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
            dbContext, request.DepartmentItemId, "department", cancellationToken);

        if (department.IsFailure)
            return Result.Failure<Guid>(department.FirstError);

        if (await ClinicScheduleRules.OverlapsAsync(dbContext, request.ProviderId, null, request.DayOfWeek,
                request.StartTime, request.EndTime, request.EffectiveFrom, request.EffectiveTo, cancellationToken))
            return Result.Failure<Guid>(ClinicScheduleRules.Overlap);

        var schedule = ClinicSchedule.Create(
            request.ProviderId, request.DepartmentItemId, department.Value, request.DayOfWeek,
            request.StartTime, request.EndTime, request.SlotMinutes, request.TimeZoneId,
            request.EffectiveFrom, request.EffectiveTo);

        await unitOfWork.Repository<ClinicSchedule>().AddAsync(schedule, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(schedule.Id);
    }
}

public sealed class UpdateClinicScheduleCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<UpdateClinicScheduleCommand, Result>
{
    public async Task<Result> Handle(UpdateClinicScheduleCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ClinicSchedule>();
        var schedule = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (schedule is null)
            return Result.Failure(Error.NotFound("ClinicSchedule.NotFound", $"Clinic session '{request.Id}' was not found."));

        var department = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
            dbContext, request.DepartmentItemId, "department", cancellationToken);

        if (department.IsFailure)
            return Result.Failure(department.FirstError);

        if (schedule.IsActive
            && await ClinicScheduleRules.OverlapsAsync(dbContext, schedule.ProviderId, schedule.Id, request.DayOfWeek,
                request.StartTime, request.EndTime, request.EffectiveFrom, request.EffectiveTo, cancellationToken))
            return Result.Failure(ClinicScheduleRules.Overlap);

        // Appointments already booked into this session keep their times; a change of hours applies to
        // what is booked from now on, which is how a clinic actually changes its hours.
        schedule.Update(request.DepartmentItemId, department.Value, request.DayOfWeek, request.StartTime,
            request.EndTime, request.SlotMinutes, request.TimeZoneId, request.EffectiveFrom, request.EffectiveTo);

        repository.Update(schedule);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class SetClinicScheduleActiveCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SetClinicScheduleActiveCommand, Result>
{
    public async Task<Result> Handle(SetClinicScheduleActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ClinicSchedule>();
        var schedule = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (schedule is null)
            return Result.Failure(Error.NotFound("ClinicSchedule.NotFound", $"Clinic session '{request.Id}' was not found."));

        if (request.IsActive && !schedule.IsActive
            && await ClinicScheduleRules.OverlapsAsync(dbContext, schedule.ProviderId, schedule.Id, schedule.DayOfWeek,
                schedule.StartTime, schedule.EndTime, schedule.EffectiveFrom, schedule.EffectiveTo, cancellationToken))
            return Result.Failure(ClinicScheduleRules.Overlap);

        if (request.IsActive)
            schedule.Activate();
        else
            schedule.Deactivate();

        repository.Update(schedule);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
