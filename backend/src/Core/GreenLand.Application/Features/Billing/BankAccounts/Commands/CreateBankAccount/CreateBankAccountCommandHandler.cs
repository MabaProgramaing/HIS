using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.BankAccounts.Commands.CreateBankAccount;

public sealed class CreateBankAccountCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateBankAccountCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateBankAccountCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var codeTaken = await dbContext.BankAccounts.AsNoTracking().AnyAsync(a => a.Code == code, cancellationToken);

        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict("BankAccount.CodeTaken", $"Bank account code '{code}' is already in use."));

        var glAccount = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.GlAccountId, cancellationToken);

        if (glAccount is null)
            return Result.Failure<Guid>(Error.Validation("BankAccount.InvalidGlAccount", "The specified GL account does not exist."));

        if (!glAccount.IsCashAccount || !glAccount.IsPostingAccount || !glAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "BankAccount.InvalidGlAccount", $"Account '{glAccount.Code}' must be an active, posting, cash-flagged account."));

        var glAccountTaken = await dbContext.BankAccounts.AsNoTracking().AnyAsync(a => a.GlAccountId == request.GlAccountId, cancellationToken);

        if (glAccountTaken)
            return Result.Failure<Guid>(Error.Conflict(
                "BankAccount.GlAccountTaken", $"Account '{glAccount.Code}' is already linked to another bank account."));

        BankAccount bankAccount;

        if (request.CompanyId is { } companyId
            && !await dbContext.Companies.AsNoTracking().AnyAsync(c => c.Id == companyId && c.IsActive, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Validation("BankAccount.InvalidCompany", "The specified company does not exist or is deactivated."));
        }

        if (request.CurrencyCode is { } currencyCode
            && !await dbContext.Currencies.AsNoTracking().AnyAsync(c => c.Code == currencyCode.Trim().ToUpperInvariant() && c.IsActive && !c.IsBaseCurrency, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Validation("BankAccount.InvalidCurrency", "The currency must be an active foreign currency; leave it empty for the base currency."));
        }

        try
        {
            bankAccount = BankAccount.Create(request.Code, request.Name, request.BankName, request.AccountNumber, request.GlAccountId, request.Iban, request.Swift);
            bankAccount.AssignCompany(request.CompanyId);
            bankAccount.SetCurrency(request.CurrencyCode);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("BankAccount.Invalid", ex.Message));
        }

        await unitOfWork.Repository<BankAccount>().AddAsync(bankAccount, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(bankAccount.Id);
    }
}
