using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PrepaidSchedules.Commands.CreatePrepaidSchedule;

public sealed class CreatePrepaidScheduleCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CreatePrepaidScheduleCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreatePrepaidScheduleCommand request, CancellationToken cancellationToken)
    {
        var prepaidAccount = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.PrepaidAccountId, cancellationToken);

        if (prepaidAccount is null || !prepaidAccount.IsPostingAccount || !prepaidAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "PrepaidSchedule.InvalidPrepaidAccount", $"Prepaid/deferred account must be an active posting account (was {(prepaidAccount is null ? "not found" : prepaidAccount.Code)})."));

        var recognitionAccount = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.RecognitionAccountId, cancellationToken);

        if (recognitionAccount is null || !recognitionAccount.IsPostingAccount || !recognitionAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "PrepaidSchedule.InvalidRecognitionAccount", $"Recognition account must be an active posting account (was {(recognitionAccount is null ? "not found" : recognitionAccount.Code)})."));

        var periodIds = request.Lines.Select(l => l.FiscalPeriodId).Distinct().ToList();
        var existingPeriodCount = await dbContext.FiscalPeriods.AsNoTracking().CountAsync(p => periodIds.Contains(p.Id), cancellationToken);

        if (existingPeriodCount != periodIds.Count)
            return Result.Failure<Guid>(Error.Validation("PrepaidSchedule.InvalidPeriod", "One or more of the specified fiscal periods do not exist."));

        PrepaidSchedule schedule;

        if (request.CompanyId is { } companyId
            && !await dbContext.Companies.AsNoTracking().AnyAsync(c => c.Id == companyId && c.IsActive, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Validation("PrepaidSchedule.InvalidCompany", "The specified company does not exist or is deactivated."));
        }

        try
        {
            schedule = PrepaidSchedule.Create(
                id => $"PPD-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.Type, request.PrepaidAccountId, request.RecognitionAccountId, request.Description);

            schedule.AssignCompany(request.CompanyId);

            foreach (var line in request.Lines)
                schedule.AddLine(line.FiscalPeriodId, line.Amount);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PrepaidSchedule.Invalid", ex.Message));
        }

        // Unlike adding a line to an already-tracked, pre-existing parent (which needs an explicit
        // child Add() -- see AddBankStatementLineCommandHandler's own comment), the parent here is
        // new too: AddAsync() on it correctly cascades Added state to the whole new graph, lines
        // included, with no separate call needed.
        await unitOfWork.Repository<PrepaidSchedule>().AddAsync(schedule, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(schedule.Id);
    }
}
