using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.PostSalesInvoice;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Billing.RecurringInvoices;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record RecurringSalesInvoiceLineDto(
    int LineNumber, Guid? ItemId, string? Description, decimal Quantity, decimal UnitPrice, InvoiceDiscountType? DiscountType,
    decimal DiscountValue, Guid? RevenueAccountId, Guid? TaxCodeId, Guid? TaxGroupId);

public sealed record RecurringSalesInvoiceRunDto(DateOnly OccurrenceDate, Guid SalesInvoiceId, string SalesInvoiceNumber, SalesInvoiceStatus Status, decimal Amount);

public sealed record RecurringSalesInvoiceDto(
    Guid Id, string Code, string Name, Guid CustomerId, string CustomerName, string? Description, string? CurrencyCode, Guid? CompanyId,
    RecurrenceFrequency Frequency, int IntervalCount, DateOnly StartDate, DateOnly? EndDate, int? MaxOccurrences, int OccurrencesGenerated,
    DateOnly? NextRunDate, DateOnly? LastRunDate, bool AutoPost, RecurringJournalStatus Status,
    IReadOnlyList<RecurringSalesInvoiceLineDto> Lines, IReadOnlyList<RecurringSalesInvoiceRunDto> RecentRuns);

public sealed record RecurringSalesInvoiceLineInput(
    Guid? ItemId, string? Description, decimal Quantity, decimal UnitPrice, InvoiceDiscountType? DiscountType = null, decimal DiscountValue = 0m,
    Guid? RevenueAccountId = null, Guid? TaxCodeId = null, Guid? TaxGroupId = null);

public sealed record RecurringSalesInvoiceGenerationDto(int Generated, IReadOnlyList<string> Skipped);

// ---- Create / update -------------------------------------------------------------------------------

/// <summary>Sets up an invoice raised on a schedule (spec §82): a service contract, rental or subscription.</summary>
public sealed record CreateRecurringSalesInvoiceCommand(
    string Code, string Name, Guid CustomerId, string? Description, IReadOnlyList<RecurringSalesInvoiceLineInput> Lines,
    RecurrenceFrequency Frequency, int IntervalCount, DateOnly StartDate, DateOnly? EndDate = null, int? MaxOccurrences = null,
    bool AutoPost = false, string? CurrencyCode = null, Guid? CompanyId = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:recurring-invoices:write";
}

/// <summary>Changes a recurring invoice's lines and schedule; invoices already raised are untouched.</summary>
public sealed record UpdateRecurringSalesInvoiceCommand(
    Guid Id, string Name, string? Description, IReadOnlyList<RecurringSalesInvoiceLineInput> Lines,
    RecurrenceFrequency Frequency, int IntervalCount, DateOnly StartDate, DateOnly? EndDate = null, int? MaxOccurrences = null,
    bool AutoPost = false) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:recurring-invoices:write";
}

public sealed class RecurringSalesInvoiceLineInputValidator : AbstractValidator<RecurringSalesInvoiceLineInput>
{
    public RecurringSalesInvoiceLineInputValidator()
    {
        RuleFor(l => l.Quantity).GreaterThan(0m);
        RuleFor(l => l.UnitPrice).GreaterThanOrEqualTo(0m);
        RuleFor(l => l.DiscountValue).GreaterThanOrEqualTo(0m);
        RuleFor(l => l.DiscountType).IsInEnum().When(l => l.DiscountType is not null);
        RuleFor(l => l.Description).MaximumLength(500);
        RuleFor(l => l).Must(l => l.ItemId is not null || !string.IsNullOrWhiteSpace(l.Description))
            .WithMessage("Each line needs an item or a description.");
    }
}

internal static class RecurringSalesInvoiceRules
{

    public static IReadOnlyList<RecurringSalesInvoiceLineDraft> Drafts(IReadOnlyList<RecurringSalesInvoiceLineInput> lines) =>
        lines.Select(l => new RecurringSalesInvoiceLineDraft(
            l.ItemId, l.Description, l.Quantity, l.UnitPrice, l.DiscountType, l.DiscountValue, l.RevenueAccountId, l.TaxCodeId, l.TaxGroupId)).ToList();
}

public sealed class CreateRecurringSalesInvoiceCommandValidator : AbstractValidator<CreateRecurringSalesInvoiceCommand>
{
    public CreateRecurringSalesInvoiceCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.Frequency).IsInEnum();
        RuleFor(x => x.IntervalCount).InclusiveBetween(1, 366);
        RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate).When(x => x.EndDate is not null);
        RuleFor(x => x.MaxOccurrences).GreaterThanOrEqualTo(1).When(x => x.MaxOccurrences is not null);
        RuleFor(x => x.CurrencyCode).Length(3).When(x => x.CurrencyCode is not null);
        RuleFor(x => x.Lines).NotEmpty().WithMessage("A recurring invoice needs at least one line.");
        RuleForEach(x => x.Lines).SetValidator(new RecurringSalesInvoiceLineInputValidator());
    }
}

public sealed class UpdateRecurringSalesInvoiceCommandValidator : AbstractValidator<UpdateRecurringSalesInvoiceCommand>
{
    public UpdateRecurringSalesInvoiceCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.Frequency).IsInEnum();
        RuleFor(x => x.IntervalCount).InclusiveBetween(1, 366);
        RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate).When(x => x.EndDate is not null);
        RuleFor(x => x.MaxOccurrences).GreaterThanOrEqualTo(1).When(x => x.MaxOccurrences is not null);
        RuleFor(x => x.Lines).NotEmpty().WithMessage("A recurring invoice needs at least one line.");
        RuleForEach(x => x.Lines).SetValidator(new RecurringSalesInvoiceLineInputValidator());
    }
}

public sealed class CreateRecurringSalesInvoiceCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<CreateRecurringSalesInvoiceCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateRecurringSalesInvoiceCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        if (await dbContext.RecurringSalesInvoices.AnyAsync(r => r.Code == code, cancellationToken))
            return Result.Failure<Guid>(Error.Conflict("RecurringInvoice.DuplicateCode", $"A recurring invoice with code '{code}' already exists."));

        var customer = await dbContext.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == request.CustomerId, cancellationToken);

        if (customer is null || !customer.IsActive)
            return Result.Failure<Guid>(Error.Validation("RecurringInvoice.InvalidCustomer", "The customer does not exist or is deactivated."));

        try
        {
            var recurring = RecurringSalesInvoice.Create(
                code, request.Name, request.CustomerId, request.Description, RecurringSalesInvoiceRules.Drafts(request.Lines),
                request.Frequency, request.IntervalCount, request.StartDate, request.EndDate, request.MaxOccurrences, request.AutoPost,
                request.CurrencyCode, request.CompanyId);

            await unitOfWork.Repository<RecurringSalesInvoice>().AddAsync(recurring, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success(recurring.Id);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("RecurringInvoice.Invalid", ex.Message));
        }
    }
}

public sealed class UpdateRecurringSalesInvoiceCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateRecurringSalesInvoiceCommand, Result>
{
    public async Task<Result> Handle(UpdateRecurringSalesInvoiceCommand request, CancellationToken cancellationToken)
    {
        var recurring = await dbContext.RecurringSalesInvoices.Include(r => r.Lines).FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (recurring is null)
            return Result.Failure(Error.NotFound("RecurringInvoice.NotFound", $"Recurring invoice '{request.Id}' was not found."));

        var previous = recurring.Lines.ToList();

        try
        {
            recurring.Revise(
                request.Name, request.Description, RecurringSalesInvoiceRules.Drafts(request.Lines),
                request.Frequency, request.IntervalCount, request.StartDate, request.EndDate, request.MaxOccurrences, request.AutoPost);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("RecurringInvoice.Invalid", ex.Message));
        }

        // Lines beyond the old count carry their own ids, which EF would otherwise take for existing rows being modified.
        dbContext.RecurringSalesInvoiceLines.RemoveRange(previous.Except(recurring.Lines));
        dbContext.RecurringSalesInvoiceLines.AddRange(recurring.Lines.Except(previous));

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record SetRecurringSalesInvoiceActiveCommand(Guid Id, bool Active) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:recurring-invoices:write";
}

public sealed class SetRecurringSalesInvoiceActiveCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<SetRecurringSalesInvoiceActiveCommand, Result>
{
    public async Task<Result> Handle(SetRecurringSalesInvoiceActiveCommand request, CancellationToken cancellationToken)
    {
        var recurring = await dbContext.RecurringSalesInvoices.FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (recurring is null)
            return Result.Failure(Error.NotFound("RecurringInvoice.NotFound", $"Recurring invoice '{request.Id}' was not found."));

        try
        {
            if (request.Active)
                recurring.Resume();
            else
                recurring.Pause();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("RecurringInvoice.InvalidTransition", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

/// <summary>Raises every occurrence due by today now, rather than waiting for the nightly job.</summary>
public sealed record GenerateDueRecurringSalesInvoicesCommand : ICommand<Result<RecurringSalesInvoiceGenerationDto>>, IRequirePermission
{
    public string PermissionCode => "billing:recurring-invoices:run";
}

public sealed class GenerateDueRecurringSalesInvoicesCommandHandler(RecurringSalesInvoiceGenerator generator)
    : IRequestHandler<GenerateDueRecurringSalesInvoicesCommand, Result<RecurringSalesInvoiceGenerationDto>>
{
    public async Task<Result<RecurringSalesInvoiceGenerationDto>> Handle(GenerateDueRecurringSalesInvoicesCommand request, CancellationToken cancellationToken) =>
        Result.Success(await generator.GenerateDueAsync(cancellationToken));
}

// ---- Query ---------------------------------------------------------------------------------------

/// <summary>CompanyId is forced to the caller's own assigned data scope where a restriction applies (spec §60),
/// regardless of what is asked for here.</summary>
public sealed record ListRecurringSalesInvoicesQuery : IQuery<Result<IReadOnlyList<RecurringSalesInvoiceDto>>>, IRequirePermission, ICompanyScopedQuery
{
    public string PermissionCode => "billing:recurring-invoices:read";

    public Guid? CompanyId { get; set; }
}

public sealed class ListRecurringSalesInvoicesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListRecurringSalesInvoicesQuery, Result<IReadOnlyList<RecurringSalesInvoiceDto>>>
{
    private const int RecentRunCount = 12;

    public async Task<Result<IReadOnlyList<RecurringSalesInvoiceDto>>> Handle(ListRecurringSalesInvoicesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.RecurringSalesInvoices.AsNoTracking().Include(r => r.Lines).AsQueryable();

        if (request.CompanyId is { } companyId)
            query = query.Where(r => r.CompanyId == companyId);

        var recurring = await query.OrderBy(r => r.Code).ToListAsync(cancellationToken);

        var customerIds = recurring.Select(r => r.CustomerId).Distinct().ToList();
        var customers = await dbContext.Customers.AsNoTracking().Where(c => customerIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);

        var ids = recurring.Select(r => r.Id).ToList();
        var runs = (await dbContext.RecurringSalesInvoiceRuns.AsNoTracking()
                .Where(r => ids.Contains(r.RecurringSalesInvoiceId))
                .Join(dbContext.SalesInvoices.AsNoTracking(), r => r.SalesInvoiceId, i => i.Id,
                    (r, i) => new { r.RecurringSalesInvoiceId, r.OccurrenceDate, r.SalesInvoiceId, i.Number, i.Status, i.Amount })
                .ToListAsync(cancellationToken))
            .ToLookup(r => r.RecurringSalesInvoiceId);

        return Result.Success<IReadOnlyList<RecurringSalesInvoiceDto>>(recurring.Select(r => new RecurringSalesInvoiceDto(
            r.Id, r.Code, r.Name, r.CustomerId, customers.GetValueOrDefault(r.CustomerId) ?? string.Empty, r.Description, r.CurrencyCode, r.CompanyId,
            r.Frequency, r.IntervalCount, r.StartDate, r.EndDate, r.MaxOccurrences, r.OccurrencesGenerated, r.NextRunDate, r.LastRunDate,
            r.AutoPost, r.Status,
            r.Lines.OrderBy(l => l.LineNumber).Select(l => new RecurringSalesInvoiceLineDto(
                l.LineNumber, l.ItemId, l.Description, l.Quantity, l.UnitPrice, l.DiscountType, l.DiscountValue, l.RevenueAccountId, l.TaxCodeId, l.TaxGroupId)).ToList(),
            runs[r.Id].OrderByDescending(x => x.OccurrenceDate).Take(RecentRunCount)
                .Select(x => new RecurringSalesInvoiceRunDto(x.OccurrenceDate, x.SalesInvoiceId, x.Number, x.Status, x.Amount)).ToList()))
            .ToList());
    }
}

// ---- Generation ----------------------------------------------------------------------------------

/// <summary>
/// Turns due occurrences into sales invoices, idempotently (spec §164). Each occurrence runs in one database transaction:
/// the invoice is drafted through the ordinary create handler (so it is priced, discounted and taxed exactly as one keyed
/// by hand), posted through the ordinary post handler when the schedule auto-posts (credit limits and sales controls
/// apply), and saved together with its <see cref="RecurringSalesInvoiceRun"/> and the schedule's advance. If any step
/// fails, nothing of that occurrence is kept -- it is reported and tried again on the next run; the run's unique
/// (recurring invoice, occurrence) key stops an overlapping run from raising it twice.
/// </summary>
public sealed class RecurringSalesInvoiceGenerator(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider clock, ICurrentUserService currentUser,
    ILogger<RecurringSalesInvoiceGenerator> logger)
{
    private const int MaxOccurrencesPerSchedulePerRun = 366;

    public async Task<RecurringSalesInvoiceGenerationDto> GenerateDueAsync(CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var generated = 0;
        var skipped = new List<string>();

        var dueIds = await dbContext.RecurringSalesInvoices.AsNoTracking()
            .Where(r => r.Status == RecurringJournalStatus.Active && r.NextRunDate != null && r.NextRunDate <= today)
            .Select(r => r.Id)
            .ToListAsync(cancellationToken);

        foreach (var id in dueIds)
        {
            for (var i = 0; i < MaxOccurrencesPerSchedulePerRun; i++)
            {
                var outcome = await GenerateNextAsync(id, today, cancellationToken);

                if (outcome is null)
                    break;

                if (outcome.IsFailure)
                {
                    skipped.Add(outcome.FirstError.Message);
                    break;
                }

                generated++;
            }
        }

        return new RecurringSalesInvoiceGenerationDto(generated, skipped);
    }

    private async Task<Result<Guid>?> GenerateNextAsync(Guid id, DateOnly today, CancellationToken cancellationToken)
    {
        (dbContext as DbContext)?.ChangeTracker.Clear();

        var recurring = await dbContext.RecurringSalesInvoices.Include(r => r.Lines).FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        if (recurring is null || !recurring.IsDue(today))
            return null;

        var occurrence = recurring.NextRunDate!.Value;

        if (await dbContext.RecurringSalesInvoiceRuns.AsNoTracking().AnyAsync(r => r.RecurringSalesInvoiceId == id && r.OccurrenceDate == occurrence, cancellationToken))
        {
            // Raised already by a run that got there first; only move the schedule on.
            recurring.RecordRun();
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return null;
        }

        try
        {
            var result = await unitOfWork.ExecuteInTransactionAsync(ct => RaiseAsync(recurring, occurrence, ct), cancellationToken);

            return result.IsSuccess
                ? result
                : Result.Failure<Guid>(Error.Validation(result.FirstError.Code, $"{recurring.Code} ({occurrence}): {result.FirstError.Message}"));
        }
        catch (DbUpdateException ex)
        {
            logger.LogInformation(ex, "Recurring invoice {Code} occurrence {Occurrence} was raised concurrently; skipped.", recurring.Code, occurrence);
            return null;
        }
    }

    private async Task<Result<Guid>> RaiseAsync(RecurringSalesInvoice recurring, DateOnly occurrence, CancellationToken cancellationToken)
    {
        var period = (await dbContext.FiscalPeriods.AsNoTracking()
                .Where(p => p.StartDate <= occurrence && p.EndDate >= occurrence)
                .ToListAsync(cancellationToken))
            .FirstOrDefault(p => p.CanAcceptPostings);

        if (period is null)
            return Result.Failure<Guid>(Error.Validation("RecurringInvoice.PeriodClosed", $"No fiscal period open for postings contains {occurrence}."));

        var created = await new CreateSalesInvoiceCommandHandler(unitOfWork, dbContext).Handle(
            new CreateSalesInvoiceCommand(
                recurring.CustomerId, period.Id, occurrence, null, null, null,
                recurring.Description ?? $"{recurring.Name} ({occurrence:yyyy-MM-dd})",
                recurring.Lines.OrderBy(l => l.LineNumber).Select(l => new SalesInvoiceLineInput(
                    l.ItemId, l.Description, l.Quantity, l.UnitPrice, l.DiscountType, l.DiscountValue, l.RevenueAccountId, l.TaxCodeId, l.TaxGroupId)).ToList(),
                CurrencyCode: recurring.CurrencyCode, CompanyId: recurring.CompanyId),
            cancellationToken);

        if (created.IsFailure)
            return created;

        if (recurring.AutoPost)
        {
            var posted = await new PostSalesInvoiceCommandHandler(dbContext, unitOfWork, clock, currentUser)
                .Handle(new PostSalesInvoiceCommand(created.Value), cancellationToken);

            if (posted.IsFailure)
                return Result.Failure<Guid>(posted.FirstError);
        }

        recurring.RecordRun();
        await unitOfWork.Repository<RecurringSalesInvoiceRun>().AddAsync(
            RecurringSalesInvoiceRun.Create(recurring.Id, occurrence, created.Value, clock.UtcNow), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return created;
    }
}

/// <summary>The nightly Hangfire run of recurring invoice generation (registered in <c>Program.cs</c>).</summary>
public sealed class RecurringSalesInvoiceJob(RecurringSalesInvoiceGenerator generator, ILogger<RecurringSalesInvoiceJob> logger)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            var result = await generator.GenerateDueAsync(cancellationToken);

            if (result.Generated > 0 || result.Skipped.Count > 0)
                logger.LogInformation("Recurring invoices: {Generated} raised; skipped: {Skipped}", result.Generated, string.Join(" | ", result.Skipped));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Recurring invoice generation failed.");
        }
    }
}
