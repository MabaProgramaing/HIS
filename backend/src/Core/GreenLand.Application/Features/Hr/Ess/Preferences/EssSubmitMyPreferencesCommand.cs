using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.EmployeePreferences.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Ess.Preferences;

/// <summary>
/// Submits or replaces the caller's own scheduling preferences (spec §162) in one shot -- a settings-form
/// shape, not a versioned history, so this always replaces the whole child set rather than diffing it.
/// Recording these is the honest, in-scope deliverable this pass makes: nothing here is guaranteed to be
/// honored, and nothing feeds <c>RosterConflictDetector</c> or any other automatic scheduling logic -- a
/// human roster planner consults the data through <c>GetOrgUnitEmployeePreferencesQuery</c> instead.
/// </summary>
public sealed record EssSubmitMyPreferencesCommand(
    List<Guid> PreferredShiftIds,
    List<UnavailabilityPeriodDto> UnavailablePeriods,
    List<DayOfWeek> PreferredDaysOff,
    Guid? PreferredOrgUnitId) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssSubmitMyPreferencesCommandValidator : AbstractValidator<EssSubmitMyPreferencesCommand>
{
    public EssSubmitMyPreferencesCommandValidator()
    {
        RuleForEach(x => x.PreferredShiftIds).NotEmpty();

        RuleForEach(x => x.UnavailablePeriods).ChildRules(period =>
        {
            period.RuleFor(p => p.EndDate).GreaterThanOrEqualTo(p => p.StartDate);
            period.RuleFor(p => p.Reason).MaximumLength(500);
        });

        RuleForEach(x => x.PreferredDaysOff).IsInEnum();
    }
}

public sealed class EssSubmitMyPreferencesCommandHandler(
    ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<EssSubmitMyPreferencesCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(EssSubmitMyPreferencesCommand request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<Guid>(employeeResult.FirstError);

        var employeeId = employeeResult.Value.Id;

        var distinctShiftIds = request.PreferredShiftIds.Distinct().ToList();

        if (distinctShiftIds.Count > 0)
        {
            var existingShiftCount = await dbContext.Shifts.AsNoTracking()
                .CountAsync(s => distinctShiftIds.Contains(s.Id), cancellationToken);

            if (existingShiftCount != distinctShiftIds.Count)
                return Result.Failure<Guid>(Error.Validation("EmployeePreference.InvalidShift", "One or more preferred shifts do not exist."));
        }

        if (request.PreferredOrgUnitId is { } orgUnitId)
        {
            var orgUnitExists = await dbContext.OrgUnits.AsNoTracking().AnyAsync(u => u.Id == orgUnitId, cancellationToken);

            if (!orgUnitExists)
                return Result.Failure<Guid>(Error.Validation("EmployeePreference.InvalidOrgUnit", "The preferred department does not exist."));
        }

        var preference = await dbContext.EmployeePreferences.FirstOrDefaultAsync(p => p.EmployeeId == employeeId, cancellationToken);

        if (preference is null)
        {
            preference = EmployeePreference.Create(employeeId, request.PreferredOrgUnitId);
            dbContext.EmployeePreferences.Add(preference);
        }
        else
        {
            preference.SetPreferredOrgUnit(request.PreferredOrgUnitId);

            var existingShifts = await dbContext.EmployeePreferredShifts.Where(s => s.EmployeePreferenceId == preference.Id).ToListAsync(cancellationToken);
            dbContext.EmployeePreferredShifts.RemoveRange(existingShifts);

            var existingPeriods = await dbContext.EmployeeUnavailablePeriods.Where(u => u.EmployeePreferenceId == preference.Id).ToListAsync(cancellationToken);
            dbContext.EmployeeUnavailablePeriods.RemoveRange(existingPeriods);

            var existingDaysOff = await dbContext.EmployeePreferredDaysOff.Where(d => d.EmployeePreferenceId == preference.Id).ToListAsync(cancellationToken);
            dbContext.EmployeePreferredDaysOff.RemoveRange(existingDaysOff);
        }

        // Stamped on every submission, including one that changes nothing: without it the row is
        // usually untouched by a resubmission (only the children are replaced), EF never marks it
        // modified, and nothing anywhere records that the employee answered.
        preference.MarkSubmitted(dateTimeProvider.UtcNow);

        // SaveChanges once now so the preference row has an Id (on first submission) before children reference it.
        await dbContext.SaveChangesAsync(cancellationToken);

        foreach (var shiftId in distinctShiftIds)
            dbContext.EmployeePreferredShifts.Add(EmployeePreferredShift.Create(preference.Id, shiftId));

        foreach (var period in request.UnavailablePeriods)
            dbContext.EmployeeUnavailablePeriods.Add(EmployeeUnavailablePeriod.Create(preference.Id, period.StartDate, period.EndDate, period.Reason));

        foreach (var dayOff in request.PreferredDaysOff.Distinct())
            dbContext.EmployeePreferredDaysOff.Add(EmployeePreferredDayOff.Create(preference.Id, dayOff));

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(preference.Id);
    }
}
