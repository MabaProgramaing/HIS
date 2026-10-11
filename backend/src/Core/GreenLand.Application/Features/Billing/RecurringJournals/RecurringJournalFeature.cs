using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateJournalEntry;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Billing.RecurringJournals;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record RecurringJournalLineDto(
    int LineNumber, Guid AccountId, string AccountCode, string AccountName, decimal Debit, decimal Credit, string? Description,
    Guid? CostCenterId, Guid? DepartmentId, Guid? ProjectId, Guid? BranchId, Guid? CompanyId = null);

public sealed record RecurringJournalRunDto(DateOnly OccurrenceDate, Guid JournalEntryId, string JournalEntryNumber, JournalEntryStatus JournalEntryStatus, DateTimeOffset GeneratedAt);

public sealed record RecurringJournalTemplateDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    RecurrenceFrequency? Frequency,
    int IntervalCount,
    DateOnly? StartDate,
    DateOnly? EndDate,
    int? MaxOccurrences,
    int OccurrencesGenerated,
    DateOnly? NextRunDate,
    DateOnly? LastRunDate,
    bool AutoPost,
    RecurringJournalStatus Status,
    decimal Amount,
    IReadOnlyList<RecurringJournalLineDto> Lines,
    IReadOnlyList<RecurringJournalRunDto> RecentRuns);

public sealed record RecurringJournalLineInput(
    Guid AccountId, decimal Debit, decimal Credit, string? Description = null,
    Guid? CostCenterId = null, Guid? DepartmentId = null, Guid? ProjectId = null, Guid? BranchId = null, Guid? CompanyId = null);

/// <summary>What one generation pass did: entries created, and templates that could not generate (with why).</summary>
public sealed record RecurringJournalGenerationDto(int Generated, IReadOnlyList<string> Skipped);

// ---- Create --------------------------------------------------------------------------------------

/// <summary>Creates a journal template (spec §176), optionally on a schedule (spec §82, §177). Leaving
/// <paramref name="Frequency"/> empty makes a plain template, used on demand.</summary>
public sealed record CreateRecurringJournalCommand(
    string Code,
    string Name,
    string? Description,
    IReadOnlyList<RecurringJournalLineInput> Lines,
    RecurrenceFrequency? Frequency = null,
    int IntervalCount = 1,
    DateOnly? StartDate = null,
    DateOnly? EndDate = null,
    int? MaxOccurrences = null,
    bool AutoPost = false) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:recurring-journals:write";
}

public sealed class CreateRecurringJournalCommandValidator : AbstractValidator<CreateRecurringJournalCommand>
{
    public CreateRecurringJournalCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.Frequency).IsInEnum().When(x => x.Frequency is not null);
        RuleFor(x => x.IntervalCount).InclusiveBetween(1, 366);
        RuleFor(x => x.StartDate).NotNull().When(x => x.Frequency is not null);
        RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate).When(x => x.EndDate is not null && x.StartDate is not null);
        RuleFor(x => x.MaxOccurrences).GreaterThanOrEqualTo(1).When(x => x.MaxOccurrences is not null);
        RuleFor(x => x.Lines).NotEmpty();
        RuleFor(x => x.Lines.Count).InclusiveBetween(2, 200).When(x => x.Lines is not null);
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.AccountId).NotEmpty();
            line.RuleFor(l => l.Debit).GreaterThanOrEqualTo(0m);
            line.RuleFor(l => l.Credit).GreaterThanOrEqualTo(0m);
            line.RuleFor(l => l.Description).MaximumLength(500);
        });
    }
}

public sealed class CreateRecurringJournalCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<CreateRecurringJournalCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateRecurringJournalCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        if (await dbContext.RecurringJournalTemplates.AnyAsync(t => t.Code == code, cancellationToken))
            return Result.Failure<Guid>(Error.Conflict("RecurringJournal.DuplicateCode", $"A journal template with code '{code}' already exists."));

        var accountIds = request.Lines.Select(l => l.AccountId).Distinct().ToList();
        var usable = await dbContext.Accounts.AsNoTracking()
            .CountAsync(a => accountIds.Contains(a.Id) && a.IsActive && a.IsPostingAccount, cancellationToken);

        if (usable != accountIds.Count)
            return Result.Failure<Guid>(Error.Validation("RecurringJournal.InvalidAccount", "Every line needs an active posting account."));

        try
        {
            var template = RecurringJournalTemplate.Create(
                code, request.Name, request.Description,
                request.Lines.Select(l => new RecurringJournalLineDraft(
                    l.AccountId, l.Debit, l.Credit, l.Description, l.CostCenterId, l.DepartmentId, l.ProjectId, l.BranchId, l.CompanyId)).ToList(),
                request.Frequency, request.IntervalCount, request.StartDate, request.EndDate, request.MaxOccurrences, request.AutoPost);

            await unitOfWork.Repository<RecurringJournalTemplate>().AddAsync(template, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success(template.Id);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("RecurringJournal.Invalid", ex.Message));
        }
    }
}

// ---- Update --------------------------------------------------------------------------------------

/// <summary>Edits a template or recurring journal: its name, lines and schedule (the code stays -- it is how people
/// refer to it). Entries already generated are untouched, and the schedule never goes back over an occurrence already
/// generated.</summary>
public sealed record UpdateRecurringJournalCommand(
    Guid Id,
    string Name,
    string? Description,
    IReadOnlyList<RecurringJournalLineInput> Lines,
    RecurrenceFrequency? Frequency = null,
    int IntervalCount = 1,
    DateOnly? StartDate = null,
    DateOnly? EndDate = null,
    int? MaxOccurrences = null,
    bool AutoPost = false) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:recurring-journals:write";
}

public sealed class UpdateRecurringJournalCommandValidator : AbstractValidator<UpdateRecurringJournalCommand>
{
    public UpdateRecurringJournalCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.Frequency).IsInEnum().When(x => x.Frequency is not null);
        RuleFor(x => x.IntervalCount).InclusiveBetween(1, 366);
        RuleFor(x => x.StartDate).NotNull().When(x => x.Frequency is not null);
        RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate).When(x => x.EndDate is not null && x.StartDate is not null);
        RuleFor(x => x.MaxOccurrences).GreaterThanOrEqualTo(1).When(x => x.MaxOccurrences is not null);
        RuleFor(x => x.Lines).NotEmpty();
        RuleFor(x => x.Lines.Count).InclusiveBetween(2, 200).When(x => x.Lines is not null);
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.AccountId).NotEmpty();
            line.RuleFor(l => l.Debit).GreaterThanOrEqualTo(0m);
            line.RuleFor(l => l.Credit).GreaterThanOrEqualTo(0m);
            line.RuleFor(l => l.Description).MaximumLength(500);
        });
    }
}

public sealed class UpdateRecurringJournalCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateRecurringJournalCommand, Result>
{
    public async Task<Result> Handle(UpdateRecurringJournalCommand request, CancellationToken cancellationToken)
    {
        var template = await dbContext.RecurringJournalTemplates.Include(t => t.Lines).FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken);

        if (template is null)
            return Result.Failure(Error.NotFound("RecurringJournal.NotFound", $"Journal template '{request.Id}' was not found."));

        var accountIds = request.Lines.Select(l => l.AccountId).Distinct().ToList();
        var usable = await dbContext.Accounts.AsNoTracking()
            .CountAsync(a => accountIds.Contains(a.Id) && a.IsActive && a.IsPostingAccount, cancellationToken);

        if (usable != accountIds.Count)
            return Result.Failure(Error.Validation("RecurringJournal.InvalidAccount", "Every line needs an active posting account."));

        var previous = template.Lines.ToList();

        try
        {
            template.Revise(
                request.Name, request.Description,
                request.Lines.Select(l => new RecurringJournalLineDraft(
                    l.AccountId, l.Debit, l.Credit, l.Description, l.CostCenterId, l.DepartmentId, l.ProjectId, l.BranchId, l.CompanyId)).ToList());
            template.SetSchedule(request.Frequency, request.IntervalCount, request.StartDate, request.EndDate, request.MaxOccurrences, request.AutoPost);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("RecurringJournal.Invalid", ex.Message));
        }

        // Lines beyond the old count carry their own ids, which EF would otherwise take for existing rows being modified.
        dbContext.RecurringJournalTemplateLines.RemoveRange(previous.Except(template.Lines));
        dbContext.RecurringJournalTemplateLines.AddRange(template.Lines.Except(previous));

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// ---- Lifecycle -----------------------------------------------------------------------------------

public sealed record SetRecurringJournalActiveCommand(Guid Id, bool Active) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:recurring-journals:write";
}

public sealed class SetRecurringJournalActiveCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<SetRecurringJournalActiveCommand, Result>
{
    public async Task<Result> Handle(SetRecurringJournalActiveCommand request, CancellationToken cancellationToken)
    {
        var template = await dbContext.RecurringJournalTemplates.FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken);

        if (template is null)
            return Result.Failure(Error.NotFound("RecurringJournal.NotFound", $"Journal template '{request.Id}' was not found."));

        try
        {
            if (request.Active)
                template.Resume();
            else
                template.Pause();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("RecurringJournal.InvalidTransition", ex.Message));
        }

        unitOfWork.Repository<RecurringJournalTemplate>().Update(template);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

/// <summary>Uses a template by hand (spec §176): drafts one journal entry from it for <paramref name="EntryDate"/>,
/// outside any schedule. The draft goes through normal submit/approve like any hand-keyed entry.</summary>
public sealed record CreateJournalFromTemplateCommand(Guid Id, DateOnly EntryDate) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:journal-entries:write";
}

public sealed class CreateJournalFromTemplateCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : IRequestHandler<CreateJournalFromTemplateCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateJournalFromTemplateCommand request, CancellationToken cancellationToken)
    {
        var template = await dbContext.RecurringJournalTemplates.AsNoTracking().Include(t => t.Lines)
            .FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken);

        if (template is null)
            return Result.Failure<Guid>(Error.NotFound("RecurringJournal.NotFound", $"Journal template '{request.Id}' was not found."));

        var entry = await RecurringJournalGenerator.BuildEntryAsync(dbContext, clock, template, request.EntryDate, cancellationToken);

        if (entry.IsFailure)
            return Result.Failure<Guid>(entry.FirstError);

        await unitOfWork.Repository<JournalEntry>().AddAsync(entry.Value, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(entry.Value.Id);
    }
}

/// <summary>Generates every scheduled occurrence due by today now, rather than waiting for the nightly job.</summary>
public sealed record GenerateDueRecurringJournalsCommand : ICommand<Result<RecurringJournalGenerationDto>>, IRequirePermission
{
    public string PermissionCode => "billing:recurring-journals:run";
}

public sealed class GenerateDueRecurringJournalsCommandHandler(RecurringJournalGenerator generator)
    : IRequestHandler<GenerateDueRecurringJournalsCommand, Result<RecurringJournalGenerationDto>>
{
    public async Task<Result<RecurringJournalGenerationDto>> Handle(GenerateDueRecurringJournalsCommand request, CancellationToken cancellationToken) =>
        Result.Success(await generator.GenerateDueAsync(cancellationToken));
}

// ---- Queries -------------------------------------------------------------------------------------

/// <summary>CompanyId is forced to the caller's own assigned data scope where a restriction applies (spec §60). A template
/// is listed when any of its lines is tagged with that company, since the company is set per line, not per template.</summary>
public sealed record ListRecurringJournalsQuery : IQuery<Result<IReadOnlyList<RecurringJournalTemplateDto>>>, IRequirePermission, ICompanyScopedQuery
{
    public string PermissionCode => "billing:recurring-journals:read";

    public Guid? CompanyId { get; set; }
}

public sealed class ListRecurringJournalsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListRecurringJournalsQuery, Result<IReadOnlyList<RecurringJournalTemplateDto>>>
{
    private const int RecentRunCount = 12;

    public async Task<Result<IReadOnlyList<RecurringJournalTemplateDto>>> Handle(ListRecurringJournalsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.RecurringJournalTemplates.AsNoTracking().Include(t => t.Lines).AsQueryable();

        if (request.CompanyId is { } companyId)
            query = query.Where(t => t.Lines.Any(l => l.CompanyId == companyId));

        var templates = await query.OrderBy(t => t.Code).ToListAsync(cancellationToken);

        var accountIds = templates.SelectMany(t => t.Lines).Select(l => l.AccountId).Distinct().ToList();
        var accounts = await dbContext.Accounts.AsNoTracking().Where(a => accountIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => new { a.Code, a.Name }, cancellationToken);

        var templateIds = templates.Select(t => t.Id).ToList();
        var runs = await dbContext.RecurringJournalRuns.AsNoTracking()
            .Where(r => templateIds.Contains(r.TemplateId))
            .Join(dbContext.JournalEntries.AsNoTracking(), r => r.JournalEntryId, e => e.Id,
                (r, e) => new { r.TemplateId, r.OccurrenceDate, r.JournalEntryId, e.Number, e.Status, r.GeneratedAt })
            .ToListAsync(cancellationToken);

        var runsByTemplate = runs.ToLookup(r => r.TemplateId);

        return Result.Success<IReadOnlyList<RecurringJournalTemplateDto>>(templates.Select(t => new RecurringJournalTemplateDto(
            t.Id, t.Code, t.Name, t.Description, t.Frequency, t.IntervalCount, t.StartDate, t.EndDate, t.MaxOccurrences,
            t.OccurrencesGenerated, t.NextRunDate, t.LastRunDate, t.AutoPost, t.Status, t.Lines.Sum(l => l.Debit),
            t.Lines.OrderBy(l => l.LineNumber).Select(l => new RecurringJournalLineDto(
                l.LineNumber, l.AccountId, accounts.GetValueOrDefault(l.AccountId)?.Code ?? string.Empty,
                accounts.GetValueOrDefault(l.AccountId)?.Name ?? string.Empty, l.Debit, l.Credit, l.Description,
                l.CostCenterId, l.DepartmentId, l.ProjectId, l.BranchId, l.CompanyId)).ToList(),
            runsByTemplate[t.Id].OrderByDescending(r => r.OccurrenceDate).Take(RecentRunCount)
                .Select(r => new RecurringJournalRunDto(r.OccurrenceDate, r.JournalEntryId, r.Number, r.Status, r.GeneratedAt)).ToList()))
            .ToList());
    }
}

// ---- Generation ----------------------------------------------------------------------------------

/// <summary>
/// Turns due occurrences into journal entries (spec §82, §177), idempotently (spec §164). Each occurrence is its own
/// transaction: the entry, its <see cref="RecurringJournalRun"/> and the template's advance are saved together, and
/// the run's unique (template, occurrence) key makes a second save of the same occurrence fail -- so a retried or
/// overlapping job can skip over work already done but never post it twice. A template whose occurrence cannot be
/// generated (no open fiscal period, a deactivated account) stops there and is retried on the next run.
/// </summary>
public sealed class RecurringJournalGenerator(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider clock, ILogger<RecurringJournalGenerator> logger)
{
    /// <summary>Bounds catch-up after a long outage; the rest follows on the next run.</summary>
    private const int MaxOccurrencesPerTemplatePerRun = 366;

    public async Task<RecurringJournalGenerationDto> GenerateDueAsync(CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var generated = 0;
        var skipped = new List<string>();

        var dueIds = await dbContext.RecurringJournalTemplates.AsNoTracking()
            .Where(t => t.Status == RecurringJournalStatus.Active && t.NextRunDate != null && t.NextRunDate <= today)
            .Select(t => t.Id)
            .ToListAsync(cancellationToken);

        foreach (var id in dueIds)
        {
            for (var i = 0; i < MaxOccurrencesPerTemplatePerRun; i++)
            {
                var outcome = await GenerateNextAsync(id, today, cancellationToken);

                if (outcome is null)
                    break;

                if (outcome.IsFailure)
                {
                    skipped.Add(outcome.FirstError.Message);
                    break;
                }

                if (outcome.Value != Guid.Empty)
                    generated++;
            }
        }

        return new RecurringJournalGenerationDto(generated, skipped);
    }

    /// <summary>Null when nothing more is due; otherwise the generated entry or why it could not be.</summary>
    private async Task<Result<Guid>?> GenerateNextAsync(Guid templateId, DateOnly today, CancellationToken cancellationToken)
    {
        // A fresh read each time: another worker may have moved the template on since the list was taken.
        (dbContext as DbContext)?.ChangeTracker.Clear();

        var template = await dbContext.RecurringJournalTemplates.Include(t => t.Lines)
            .FirstOrDefaultAsync(t => t.Id == templateId, cancellationToken);

        if (template is null || !template.IsDue(today))
            return null;

        var occurrence = template.NextRunDate!.Value;

        if (await dbContext.RecurringJournalRuns.AsNoTracking().AnyAsync(r => r.TemplateId == templateId && r.OccurrenceDate == occurrence, cancellationToken))
        {
            // Generated already by an attempt that saved its run but not the advance -- only move on.
            template.RecordRun();
            unitOfWork.Repository<RecurringJournalTemplate>().Update(template);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success(Guid.Empty);
        }

        var entry = await BuildEntryAsync(dbContext, clock, template, occurrence, cancellationToken);

        if (entry.IsFailure)
            return Result.Failure<Guid>(Error.Validation(entry.FirstError.Code, $"{template.Code} ({occurrence}): {entry.FirstError.Message}"));

        try
        {
            if (template.AutoPost)
            {
                entry.Value.SubmitForApproval();
                entry.Value.Approve();
                entry.Value.Post(clock.UtcNow);
            }
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("RecurringJournal.InvalidEntry", $"{template.Code} ({occurrence}): {ex.Message}"));
        }

        template.RecordRun();

        await unitOfWork.Repository<JournalEntry>().AddAsync(entry.Value, cancellationToken);
        await unitOfWork.Repository<RecurringJournalRun>().AddAsync(
            RecurringJournalRun.Create(template.Id, occurrence, entry.Value.Id, clock.UtcNow), cancellationToken);
        unitOfWork.Repository<RecurringJournalTemplate>().Update(template);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
        {
            // The unique occurrence key (or the template's row version) says another run got here first.
            logger.LogInformation(ex, "Recurring journal {Code} occurrence {Occurrence} was generated concurrently; skipped.", template.Code, occurrence);
            return null;
        }

        return Result.Success(entry.Value.Id);
    }

    /// <summary>The template's lines as a Draft journal entry dated <paramref name="entryDate"/>, in the open fiscal
    /// period containing it, built by the same rules as a hand-keyed entry.</summary>
    internal static async Task<Result<JournalEntry>> BuildEntryAsync(
        IApplicationDbContext dbContext, IDateTimeProvider clock, RecurringJournalTemplate template, DateOnly entryDate, CancellationToken cancellationToken)
    {
        var period = await dbContext.FiscalPeriods.AsNoTracking()
            .Where(p => p.StartDate <= entryDate && p.EndDate >= entryDate)
            .FirstOrDefaultAsync(cancellationToken);

        if (period is null || !period.CanAcceptPostings)
            return Result.Failure<JournalEntry>(Error.Validation(
                "RecurringJournal.PeriodClosed", $"No fiscal period open for postings contains {entryDate}."));

        var baseCurrency = await dbContext.Currencies.AsNoTracking().Where(c => c.IsBaseCurrency).Select(c => c.Code).FirstOrDefaultAsync(cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<JournalEntry>(Error.Validation("RecurringJournal.NoBaseCurrency", "No base currency is configured yet."));

        var lines = template.Lines.OrderBy(l => l.LineNumber)
            .Select(l => new CreateJournalEntryLineInput(
                l.AccountId, l.Debit, l.Credit, baseCurrency, l.Description,
                CostCenterId: l.CostCenterId, BranchId: l.BranchId, DepartmentId: l.DepartmentId, ProjectId: l.ProjectId, CompanyId: l.CompanyId))
            .ToList();

        return await JournalEntryBuilder.BuildAsync(
            dbContext, clock, period.Id, entryDate, $"{template.Name} ({entryDate:yyyy-MM-dd})", lines,
            sourceType: "RecurringJournal", sourceId: template.Id, cancellationToken);
    }
}

/// <summary>The nightly Hangfire run of recurring journal generation (registered in <c>Program.cs</c>).</summary>
public sealed class RecurringJournalJob(RecurringJournalGenerator generator, ILogger<RecurringJournalJob> logger)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            var result = await generator.GenerateDueAsync(cancellationToken);

            if (result.Generated > 0 || result.Skipped.Count > 0)
                logger.LogInformation("Recurring journals: {Generated} generated; skipped: {Skipped}", result.Generated, string.Join(" | ", result.Skipped));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A failed run must not take the scheduler down; the next run picks up where this one stopped.
            logger.LogError(exception, "Recurring journal generation failed.");
        }
    }
}
