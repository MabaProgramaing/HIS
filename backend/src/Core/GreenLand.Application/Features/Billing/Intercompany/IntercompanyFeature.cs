using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PostingRules;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Intercompany;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record IntercompanyTransactionDto(
    Guid Id,
    string Number,
    IntercompanyTransactionType Type,
    Guid FromCompanyId,
    string FromCompanyCode,
    Guid ToCompanyId,
    string ToCompanyCode,
    DateOnly TransactionDate,
    Guid FiscalPeriodId,
    decimal Amount,
    string? Description,
    Guid FromAccountId,
    Guid ToAccountId,
    Guid DueFromAccountId,
    Guid DueToAccountId,
    IntercompanyTransactionStatus Status,
    Guid? JournalEntryId,
    Guid? VoidJournalEntryId);

// ---- Create --------------------------------------------------------------------------------------

/// <summary>Drafts a transaction between two group companies (spec §49). <paramref name="FromCompanyId"/> provides
/// (sells, serves, recharges, lends -- or, for a settlement, is paid); <paramref name="ToCompanyId"/> receives (or pays).
/// Due From/Due To left null come from the "IntercompanyTransactionPosted" posting rule.</summary>
public sealed record CreateIntercompanyTransactionCommand(
    IntercompanyTransactionType Type,
    Guid FromCompanyId,
    Guid ToCompanyId,
    DateOnly TransactionDate,
    Guid FiscalPeriodId,
    decimal Amount,
    Guid FromAccountId,
    Guid ToAccountId,
    string? Description = null,
    Guid? DueFromAccountId = null,
    Guid? DueToAccountId = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:intercompany:write";
}

public sealed class CreateIntercompanyTransactionCommandValidator : AbstractValidator<CreateIntercompanyTransactionCommand>
{
    public CreateIntercompanyTransactionCommandValidator()
    {
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.FromCompanyId).NotEmpty();
        RuleFor(x => x.ToCompanyId).NotEmpty().NotEqual(x => x.FromCompanyId).WithMessage("The two companies must differ.");
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.FromAccountId).NotEmpty();
        RuleFor(x => x.ToAccountId).NotEmpty();
        RuleFor(x => x.Description).MaximumLength(1000);
    }
}

public sealed class CreateIntercompanyTransactionCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CreateIntercompanyTransactionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateIntercompanyTransactionCommand request, CancellationToken cancellationToken)
    {
        var companyIds = new[] { request.FromCompanyId, request.ToCompanyId };
        var activeCompanies = await dbContext.Companies.AsNoTracking().CountAsync(c => companyIds.Contains(c.Id) && c.IsActive, cancellationToken);

        if (activeCompanies != 2)
            return Fail("Intercompany.InvalidCompany", "Both companies must exist and be active.");

        if (!await dbContext.FiscalPeriods.AsNoTracking().AnyAsync(p => p.Id == request.FiscalPeriodId, cancellationToken))
            return Fail("Intercompany.InvalidFiscalPeriod", "The specified fiscal period does not exist.");

        var dues = await PostingRuleResolver.ResolveAsync(
            dbContext, PostingRuleEvents.IntercompanyTransactionPosted, request.DueFromAccountId, request.DueToAccountId, cancellationToken);

        if (dues.MissingSide is not null)
            return Result.Failure<Guid>(PostingRuleResolver.NoAccountError(dues.MissingSide == "debit" ? "Due From" : "Due To", PostingRuleEvents.IntercompanyTransactionPosted));

        var accountIds = new[] { request.FromAccountId, request.ToAccountId, dues.DebitAccountId!.Value, dues.CreditAccountId!.Value }.Distinct().ToList();
        var accounts = await dbContext.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id) && a.IsActive && a.IsPostingAccount)
            .ToDictionaryAsync(a => a.Id, a => a.Type, cancellationToken);

        if (accounts.Count != accountIds.Count)
            return Fail("Intercompany.InvalidAccount", "Every account must be an active posting account.");

        // Trading is eliminated on consolidation revenue against expense; loans and settlements move real cash, which
        // must not be. Holding each kind to its side of the ledger keeps every elimination balanced.
        static bool IsProfitAndLoss(AccountType type) => type is AccountType.Revenue or AccountType.Expense;
        var trading = request.Type is IntercompanyTransactionType.Sale or IntercompanyTransactionType.Service or IntercompanyTransactionType.CostRecharge;

        if (IsProfitAndLoss(accounts[request.FromAccountId]) != trading || IsProfitAndLoss(accounts[request.ToAccountId]) != trading)
        {
            return Fail("Intercompany.AccountKind", trading
                ? "A sale, service or cost recharge is booked to revenue/expense accounts on both sides."
                : "A loan or settlement is booked to balance-sheet accounts (e.g. cash) on both sides.");
        }

        try
        {
            var transaction = IntercompanyTransaction.Create(
                id => $"ICT-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.Type, request.FromCompanyId, request.ToCompanyId, request.TransactionDate, request.FiscalPeriodId, request.Amount,
                request.FromAccountId, request.ToAccountId, dues.DebitAccountId.Value, dues.CreditAccountId.Value, request.Description);

            await unitOfWork.Repository<IntercompanyTransaction>().AddAsync(transaction, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success(transaction.Id);
        }
        catch (ArgumentException ex)
        {
            return Fail("Intercompany.Invalid", ex.Message);
        }
    }

    private static Result<Guid> Fail(string code, string message) => Result.Failure<Guid>(Error.Validation(code, message));
}

// ---- Post ------------------------------------------------------------------------------------------

/// <summary>Posts the transaction as one journal entry balanced for each company on its own, every line tagged with
/// its company and the other as trading partner. Driven straight through Submit/Approve/Post like an invoice: the
/// separate post permission is the checker.</summary>
public sealed record PostIntercompanyTransactionCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:intercompany:post";
}

public sealed class PostIntercompanyTransactionCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<PostIntercompanyTransactionCommand, Result>
{
    public async Task<Result> Handle(PostIntercompanyTransactionCommand request, CancellationToken cancellationToken)
    {
        var transaction = await dbContext.IntercompanyTransactions.FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken);

        if (transaction is null)
            return Result.Failure(Error.NotFound("Intercompany.NotFound", $"Intercompany transaction '{request.Id}' was not found."));

        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure(Error.Validation("Intercompany.NoBaseCurrency", "No base currency is configured yet."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == transaction.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure(Error.Validation(
                "Intercompany.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var companyIds = new[] { transaction.FromCompanyId, transaction.ToCompanyId };

        if (await dbContext.Companies.AsNoTracking().CountAsync(c => companyIds.Contains(c.Id) && c.IsActive, cancellationToken) != 2)
            return Result.Failure(Error.Validation("Intercompany.InvalidCompany", "Both companies must still be active."));

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            transaction.FiscalPeriodId,
            transaction.TransactionDate,
            $"Intercompany {transaction.Type} {transaction.Number}" + (transaction.Description is null ? "" : $" -- {transaction.Description}"),
            sourceType: "IntercompanyTransaction",
            sourceId: transaction.Id);

        try
        {
            foreach (var leg in transaction.Legs())
            {
                journalEntry.AddLine(JournalEntryLine.Create(
                    leg.AccountId, leg.Debit, leg.Credit, baseCurrency.Code, 1m, leg.Debit, leg.Credit,
                    companyId: leg.CompanyId, intercompanyPartnerId: leg.PartnerId));
            }

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            transaction.MarkPosted(journalEntry.Id);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("Intercompany.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("Intercompany.Invalid", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        unitOfWork.Repository<IntercompanyTransaction>().Update(transaction);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Void / Cancel -----------------------------------------------------------------------------------

/// <summary>Reverses a posted transaction's entry into the chosen period; the reversal keeps every line's company and
/// partner, so both companies' books and the reconciliation return to where they were.</summary>
public sealed record VoidIntercompanyTransactionCommand(Guid Id, Guid FiscalPeriodId, DateOnly EntryDate) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:intercompany:post";
}

public sealed class VoidIntercompanyTransactionCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<VoidIntercompanyTransactionCommand, Result>
{
    public async Task<Result> Handle(VoidIntercompanyTransactionCommand request, CancellationToken cancellationToken)
    {
        var transaction = await dbContext.IntercompanyTransactions.FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken);

        if (transaction is null)
            return Result.Failure(Error.NotFound("Intercompany.NotFound", $"Intercompany transaction '{request.Id}' was not found."));

        if (transaction.Status != IntercompanyTransactionStatus.Posted || transaction.JournalEntryId is null)
            return Result.Failure(Error.Validation("Intercompany.NotPosted", $"Only a posted transaction can be voided (this one is {transaction.Status})."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure(Error.Validation(
                "Intercompany.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var original = await dbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == transaction.JournalEntryId, cancellationToken);
        JournalEntry reversal;

        try
        {
            reversal = JournalEntry.CreateReversal(
                original,
                id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.FiscalPeriodId,
                request.EntryDate,
                $"Void of intercompany {transaction.Number}");

            reversal.SubmitForApproval();
            reversal.Approve();
            reversal.Post(dateTimeProvider.UtcNow);

            original.MarkReversed(reversal.Id);
            transaction.MarkVoided(reversal.Id);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("Intercompany.InvalidTransition", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(reversal, cancellationToken);
        unitOfWork.Repository<JournalEntry>().Update(original);
        unitOfWork.Repository<IntercompanyTransaction>().Update(transaction);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed record CancelIntercompanyTransactionCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:intercompany:write";
}

public sealed class CancelIntercompanyTransactionCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<CancelIntercompanyTransactionCommand, Result>
{
    public async Task<Result> Handle(CancelIntercompanyTransactionCommand request, CancellationToken cancellationToken)
    {
        var transaction = await dbContext.IntercompanyTransactions.FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken);

        if (transaction is null)
            return Result.Failure(Error.NotFound("Intercompany.NotFound", $"Intercompany transaction '{request.Id}' was not found."));

        try
        {
            transaction.Cancel();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("Intercompany.InvalidTransition", ex.Message));
        }

        unitOfWork.Repository<IntercompanyTransaction>().Update(transaction);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- List ------------------------------------------------------------------------------------------

public sealed record ListIntercompanyTransactionsQuery(Guid? CompanyId = null) : IQuery<Result<IReadOnlyList<IntercompanyTransactionDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:intercompany:read";
}

public sealed class ListIntercompanyTransactionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListIntercompanyTransactionsQuery, Result<IReadOnlyList<IntercompanyTransactionDto>>>
{
    public async Task<Result<IReadOnlyList<IntercompanyTransactionDto>>> Handle(ListIntercompanyTransactionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.IntercompanyTransactions.AsNoTracking();

        if (request.CompanyId is { } companyId)
            query = query.Where(t => t.FromCompanyId == companyId || t.ToCompanyId == companyId);

        var transactions = await query.OrderByDescending(t => t.TransactionDate).ThenByDescending(t => t.Number).ToListAsync(cancellationToken);
        var codes = await dbContext.Companies.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Code, cancellationToken);

        return Result.Success<IReadOnlyList<IntercompanyTransactionDto>>(transactions
            .Select(t => new IntercompanyTransactionDto(
                t.Id, t.Number, t.Type, t.FromCompanyId, codes.GetValueOrDefault(t.FromCompanyId, "?"), t.ToCompanyId, codes.GetValueOrDefault(t.ToCompanyId, "?"),
                t.TransactionDate, t.FiscalPeriodId, t.Amount, t.Description, t.FromAccountId, t.ToAccountId, t.DueFromAccountId, t.DueToAccountId,
                t.Status, t.JournalEntryId, t.VoidJournalEntryId))
            .ToList());
    }
}
