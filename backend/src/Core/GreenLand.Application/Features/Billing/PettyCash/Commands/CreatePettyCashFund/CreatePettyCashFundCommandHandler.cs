using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PettyCash.Commands.CreatePettyCashFund;

public sealed class CreatePettyCashFundCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreatePettyCashFundCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreatePettyCashFundCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var codeTaken = await dbContext.PettyCashFunds.AsNoTracking().AnyAsync(f => f.Code == code, cancellationToken);

        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict("PettyCashFund.CodeTaken", $"Petty cash fund code '{code}' is already in use."));

        var fundAccount = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.FundAccountId, cancellationToken);

        if (fundAccount is null)
            return Result.Failure<Guid>(Error.Validation("PettyCashFund.InvalidFundAccount", "The specified GL account does not exist."));

        if (!fundAccount.IsCashAccount || !fundAccount.IsPostingAccount || !fundAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "PettyCashFund.InvalidFundAccount", $"Account '{fundAccount.Code}' must be an active, posting, cash-flagged account."));

        var fundAccountTaken = await dbContext.PettyCashFunds.AsNoTracking().AnyAsync(f => f.FundAccountId == request.FundAccountId, cancellationToken);

        if (fundAccountTaken)
            return Result.Failure<Guid>(Error.Conflict(
                "PettyCashFund.FundAccountTaken", $"Account '{fundAccount.Code}' is already linked to another petty cash fund."));

        PettyCashFund fund;

        if (request.CompanyId is { } companyId
            && !await dbContext.Companies.AsNoTracking().AnyAsync(c => c.Id == companyId && c.IsActive, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Validation("PettyCashFund.InvalidCompany", "The specified company does not exist or is deactivated."));
        }

        try
        {
            fund = PettyCashFund.Create(request.Code, request.Name, request.CustodianName, request.FundAccountId, request.ImprestAmount);
            fund.AssignCompany(request.CompanyId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PettyCashFund.Invalid", ex.Message));
        }

        await unitOfWork.Repository<PettyCashFund>().AddAsync(fund, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(fund.Id);
    }
}
