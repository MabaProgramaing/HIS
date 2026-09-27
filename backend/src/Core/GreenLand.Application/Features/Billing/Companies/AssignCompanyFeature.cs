using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Companies;

/// <summary>
/// Moves a long-lived posting source -- a bank account, petty cash fund or fixed asset -- to a group company, or out of
/// any with null (spec §47). What it posts from then on is tagged with that company; entries already posted keep the
/// company they were posted with, as posted history should.
/// </summary>
public sealed record AssignBankAccountCompanyCommand(Guid Id, Guid? CompanyId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:bank-accounts:write";
}

public sealed record AssignPettyCashFundCompanyCommand(Guid Id, Guid? CompanyId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:petty-cash:write";
}

public sealed record AssignFixedAssetCompanyCommand(Guid Id, Guid? CompanyId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:fixed-assets:write";
}

public sealed class AssignCompanyCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork) :
    IRequestHandler<AssignBankAccountCompanyCommand, Result>,
    IRequestHandler<AssignPettyCashFundCompanyCommand, Result>,
    IRequestHandler<AssignFixedAssetCompanyCommand, Result>
{
    public Task<Result> Handle(AssignBankAccountCompanyCommand request, CancellationToken cancellationToken) =>
        AssignAsync(dbContext.BankAccounts, request.Id, request.CompanyId, "BankAccount", (a, c) => a.AssignCompany(c), cancellationToken);

    public Task<Result> Handle(AssignPettyCashFundCompanyCommand request, CancellationToken cancellationToken) =>
        AssignAsync(dbContext.PettyCashFunds, request.Id, request.CompanyId, "PettyCashFund", (f, c) => f.AssignCompany(c), cancellationToken);

    public Task<Result> Handle(AssignFixedAssetCompanyCommand request, CancellationToken cancellationToken) =>
        AssignAsync(dbContext.FixedAssets, request.Id, request.CompanyId, "FixedAsset", (a, c) => a.AssignCompany(c), cancellationToken);

    private async Task<Result> AssignAsync<T>(
        DbSet<T> set, Guid id, Guid? companyId, string code, Action<T, Guid?> assign, CancellationToken cancellationToken)
        where T : GreenLand.Domain.Common.AuditableEntity
    {
        var entity = await set.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

        if (entity is null)
            return Result.Failure(Error.NotFound($"{code}.NotFound", $"{code} '{id}' was not found."));

        if (companyId is { } company && !await dbContext.Companies.AsNoTracking().AnyAsync(c => c.Id == company && c.IsActive, cancellationToken))
            return Result.Failure(Error.Validation($"{code}.InvalidCompany", "The specified company does not exist or is deactivated."));

        assign(entity, companyId);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
