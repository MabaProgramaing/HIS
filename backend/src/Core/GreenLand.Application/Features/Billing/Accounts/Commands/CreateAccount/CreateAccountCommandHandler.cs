using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Accounts.Commands.CreateAccount;

public sealed class CreateAccountCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateAccountCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateAccountCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var codeTaken = await dbContext.Accounts.AsNoTracking().AnyAsync(a => a.Code == code, cancellationToken);

        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict("Account.CodeTaken", $"Account code '{code}' is already in use."));

        if (request.ParentAccountId is { } parentId)
        {
            var parentExists = await dbContext.Accounts.AsNoTracking().AnyAsync(a => a.Id == parentId, cancellationToken);

            if (!parentExists)
                return Result.Failure<Guid>(Error.NotFound("Account.ParentNotFound", $"Parent account '{parentId}' was not found."));
        }

        Account account;

        try
        {
            account = Account.Create(
                request.Code, request.Name, request.Type, request.IsPostingAccount, request.ParentAccountId,
                request.IsCashAccount, request.CashFlowCategory);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Account.Invalid", ex.Message));
        }

        await unitOfWork.Repository<Account>().AddAsync(account, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(account.Id);
    }
}
