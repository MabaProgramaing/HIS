using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.CarePlans.DTOs;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.CarePlans;

/// <summary>
/// A care plan's measured goal and where the patient stands against it: the score when the plan began (the
/// last one before it, else the first one after), the latest score, and whether it meets the target.
/// </summary>
public sealed record CarePlanOutcomeTargetDto(
    string InstrumentCode, string ShortName, decimal TargetScore, DateOnly? TargetDate, bool HigherIsBetter,
    decimal? BaselineScore, DateTimeOffset? BaselineAt, decimal? LatestScore, DateTimeOffset? LatestAt, bool Reached);

/// <summary>Sets a care plan's measured goal, or clears it when <paramref name="InstrumentCode"/> is null.</summary>
public sealed record SetCarePlanOutcomeTargetCommand(Guid Id, string? InstrumentCode, decimal? TargetScore, DateOnly? TargetDate)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:care-plans:write";
}

public sealed class SetCarePlanOutcomeTargetCommandValidator : AbstractValidator<SetCarePlanOutcomeTargetCommand>
{
    public SetCarePlanOutcomeTargetCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.InstrumentCode).MaximumLength(32);
        RuleFor(x => x.TargetScore).NotNull().When(x => !string.IsNullOrWhiteSpace(x.InstrumentCode))
            .WithMessage("A measured goal needs its target score.");
    }
}

public static class CarePlanOutcomeTarget
{
    /// <summary>Applies a requested goal to a plan; failure when the instrument is unknown or the score off its scale.</summary>
    public static Result Apply(CarePlan plan, string? instrumentCode, decimal? targetScore, DateOnly? targetDate)
    {
        if (string.IsNullOrWhiteSpace(instrumentCode))
        {
            plan.ClearOutcomeTarget();
            return Result.Success();
        }

        if (OutcomeInstruments.Find(instrumentCode) is not { } instrument)
            return Result.Failure(Error.Validation("CarePlan.UnknownInstrument", $"'{instrumentCode}' is not an outcome instrument."));

        if (targetScore is not { } score)
            return Result.Failure(Error.Validation("CarePlan.TargetScoreRequired", "A measured goal needs its target score."));

        try
        {
            plan.SetOutcomeTarget(instrument, score, targetDate);
            return Result.Success();
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("CarePlan.InvalidTarget", ex.Message));
        }
    }

    /// <summary>Adds each plan's measured goal and the patient's progress against it.</summary>
    public static async Task<List<CarePlanDto>> WithProgressAsync(
        IApplicationDbContext dbContext, List<CarePlanDto> plans, CancellationToken cancellationToken)
    {
        var ids = plans.Select(p => p.Id).ToList();
        var targets = await dbContext.CarePlans.AsNoTracking()
            .Where(c => ids.Contains(c.Id) && c.OutcomeInstrumentCode != null)
            .Select(c => new { c.Id, c.PatientId, c.CreatedAt, c.OutcomeInstrumentCode, c.OutcomeTargetScore, c.OutcomeTargetDate })
            .ToListAsync(cancellationToken);

        if (targets.Count == 0)
            return plans;

        var patientIds = targets.Select(t => t.PatientId).Distinct().ToList();
        var codes = targets.Select(t => t.OutcomeInstrumentCode!).Distinct().ToList();
        var measures = await dbContext.OutcomeMeasures.AsNoTracking()
            .Where(m => patientIds.Contains(m.PatientId) && codes.Contains(m.InstrumentCode) && m.EnteredInErrorAt == null)
            .Select(m => new { m.PatientId, m.InstrumentCode, m.Total, m.AssessedAt })
            .ToListAsync(cancellationToken);

        var byId = targets.ToDictionary(t => t.Id);
        return
        [
            .. plans.Select(plan =>
            {
                if (!byId.TryGetValue(plan.Id, out var target) || OutcomeInstruments.Find(target.OutcomeInstrumentCode!) is not { } instrument)
                    return plan;

                // Ordered in memory: the SQLite test provider cannot order by DateTimeOffset.
                var scores = measures
                    .Where(m => m.PatientId == target.PatientId && m.InstrumentCode == instrument.Code)
                    .OrderBy(m => m.AssessedAt)
                    .ToList();
                var baseline = scores.LastOrDefault(m => m.AssessedAt <= target.CreatedAt) ?? scores.FirstOrDefault();
                var latest = scores.LastOrDefault();
                var score = target.OutcomeTargetScore!.Value;

                return plan with
                {
                    OutcomeTarget = new CarePlanOutcomeTargetDto(
                        instrument.Code, instrument.ShortName, score, target.OutcomeTargetDate, instrument.HigherIsBetter,
                        baseline?.Total, baseline?.AssessedAt, latest?.Total, latest?.AssessedAt,
                        latest?.Total is { } latestTotal && CarePlan.Meets(instrument, latestTotal, score)),
                };
            }),
        ];
    }
}

public sealed class SetCarePlanOutcomeTargetCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SetCarePlanOutcomeTargetCommand, Result>
{
    public async Task<Result> Handle(SetCarePlanOutcomeTargetCommand request, CancellationToken cancellationToken)
    {
        var plan = await dbContext.CarePlans.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);
        if (plan is null)
            return Result.Failure(Error.NotFound("CarePlan.NotFound", $"Care plan '{request.Id}' was not found."));

        Result applied;
        try
        {
            applied = CarePlanOutcomeTarget.Apply(plan, request.InstrumentCode, request.TargetScore, request.TargetDate);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("CarePlan.NotActive", ex.Message));
        }

        if (applied.IsFailure)
            return applied;

        unitOfWork.Repository<CarePlan>().Update(plan);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
