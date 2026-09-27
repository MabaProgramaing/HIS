using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Accruals.Commands.CreateAccrual;

public sealed class CreateAccrualCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CreateAccrualCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateAccrualCommand request, CancellationToken cancellationToken)
    {
        var accrualAccount = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.AccrualAccountId, cancellationToken);

        if (accrualAccount is null || !accrualAccount.IsPostingAccount || !accrualAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "Accrual.InvalidAccrualAccount", $"Accrual account must be an active posting account (was {(accrualAccount is null ? "not found" : accrualAccount.Code)})."));

        var recognitionAccount = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.RecognitionAccountId, cancellationToken);

        if (recognitionAccount is null || !recognitionAccount.IsPostingAccount || !recognitionAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "Accrual.InvalidRecognitionAccount", $"Recognition account must be an active posting account (was {(recognitionAccount is null ? "not found" : recognitionAccount.Code)})."));

        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<Guid>(Error.Validation("Accrual.NoBaseCurrency", "No base currency is configured yet."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "Accrual.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        if (request.CompanyId is { } companyId
            && !await dbContext.Companies.AsNoTracking().AnyAsync(c => c.Id == companyId && c.IsActive, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Validation("Accrual.InvalidCompany", "The specified company does not exist or is deactivated."));
        }

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            request.FiscalPeriodId,
            request.EntryDate,
            request.Description ?? $"{request.Type} of {request.Amount}",
            sourceType: "Accrual",
            sourceId: null);

        Accrual accrual;

        try
        {
            if (request.Type == AccrualType.ExpenseAccrual)
            {
                journalEntry.AddLine(JournalEntryLine.Create(request.RecognitionAccountId, request.Amount, 0m, baseCurrency.Code, 1m, request.Amount, 0m, companyId: request.CompanyId));
                journalEntry.AddLine(JournalEntryLine.Create(request.AccrualAccountId, 0m, request.Amount, baseCurrency.Code, 1m, 0m, request.Amount, companyId: request.CompanyId));
            }
            else
            {
                journalEntry.AddLine(JournalEntryLine.Create(request.AccrualAccountId, request.Amount, 0m, baseCurrency.Code, 1m, request.Amount, 0m, companyId: request.CompanyId));
                journalEntry.AddLine(JournalEntryLine.Create(request.RecognitionAccountId, 0m, request.Amount, baseCurrency.Code, 1m, 0m, request.Amount, companyId: request.CompanyId));
            }

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            accrual = Accrual.Create(
                id => $"ACR-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.Type, request.AccrualAccountId, request.RecognitionAccountId, request.Amount, request.EntryDate, request.Description, journalEntry.Id);

            accrual.AssignCompany(request.CompanyId);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Accrual.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Accrual.Invalid", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        await unitOfWork.Repository<Accrual>().AddAsync(accrual, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(accrual.Id);
    }
}
