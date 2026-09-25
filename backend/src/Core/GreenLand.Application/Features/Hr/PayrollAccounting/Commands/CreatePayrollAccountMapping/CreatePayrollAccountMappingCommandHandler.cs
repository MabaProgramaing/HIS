using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PayrollAccounting.Commands.CreatePayrollAccountMapping;

/// <summary>
/// Creates a payroll-to-GL account mapping, and now checks the account it names (HIS-231).
///
/// <para>
/// <b>What was wrong.</b> The component and the cost centre were both resolved and refused if missing, and
/// the <c>AccountCode</c> — the field the whole mapping exists for — was accepted as any non-empty string.
/// A chart of accounts <i>does</i> exist (<c>Billing.Accounts</c>), and its own posting path checks three
/// things about a code before letting money touch it: that the account exists, that it is active, and that
/// it is a posting account rather than a header. This mapping checked none of them.
/// </para>
///
/// <para>
/// <b>What it cost.</b> <c>GeneratePayrollJournalEntryCommandHandler</c> resolves each payroll component
/// through this mapping, builds a balanced double-entry journal and takes a SHA-256 checksum over the sorted
/// lines. <b>A typo'd or header account code was accepted silently, checksummed as if correct, and surfaced
/// only when a human keyed the export into whatever system receives it</b> — at which point the checksum
/// certifies the wrong thing faithfully.
/// </para>
///
/// <para>
/// <b>Three refusals rather than one.</b> The estate has both shapes — <c>AddBudgetLine</c> folds all three
/// into <i>"must be an active posting account"</i>, <c>CreateSystemJournalEntry</c> names the header case on
/// its own. Named separately here because an administrator keying a chart of accounts needs to know which of
/// the three they hit: a typo, a retired account and a header are three different corrections.
/// </para>
/// </summary>
public sealed class CreatePayrollAccountMappingCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreatePayrollAccountMappingCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreatePayrollAccountMappingCommand request, CancellationToken cancellationToken)
    {
        if (request.PayrollComponentId is not null && await unitOfWork.Repository<PayrollComponent>().GetByIdAsync(request.PayrollComponentId.Value, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("PayrollComponent.NotFound", $"Payroll component '{request.PayrollComponentId}' was not found."));

        if (request.CostCenterId is not null && await unitOfWork.Repository<CostCenter>().GetByIdAsync(request.CostCenterId.Value, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("CostCenter.NotFound", $"Cost center '{request.CostCenterId}' was not found."));

        // Trimmed before the lookup because PayrollAccountMapping.Create trims before storing: a code that
        // would be saved as "5100" must not be looked up as " 5100 " and reported missing.
        var code = request.AccountCode?.Trim() ?? string.Empty;

        var account = await dbContext.Accounts.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Code == code, cancellationToken);

        if (account is null)
            return Result.Failure<Guid>(Error.NotFound(
                "PayrollAccountMapping.AccountNotFound",
                $"Account '{code}' does not exist in the chart of accounts."));

        if (!account.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "PayrollAccountMapping.AccountInactive",
                $"Account '{account.Code}' is inactive and cannot be mapped."));

        if (!account.IsPostingAccount)
            return Result.Failure<Guid>(Error.Validation(
                "PayrollAccountMapping.NotPostingAccount",
                $"Account '{account.Code}' is a header account and cannot receive postings."));

        // The name is taken from the account, not from the request. It is a LABEL for a code that is now
        // known to exist, and two sources for one fact drift: a mapping created today with the right name
        // keeps it after the account is renamed tomorrow, and nothing reconciles them. The request still
        // carries AccountName -- the API shape is unchanged -- but what is stored is what the chart says.
        var mapping = PayrollAccountMapping.Create(
            request.ComponentType, request.PayrollComponentId, request.CostCenterId, account.Code, account.Name);

        await unitOfWork.Repository<PayrollAccountMapping>().AddAsync(mapping, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(mapping.Id);
    }
}
