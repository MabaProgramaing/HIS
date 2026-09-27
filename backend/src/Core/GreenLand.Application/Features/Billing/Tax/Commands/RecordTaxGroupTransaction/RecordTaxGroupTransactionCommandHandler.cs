using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Tax.Commands.RecordTaxGroupTransaction;

public sealed class RecordTaxGroupTransactionCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordTaxGroupTransactionCommand, Result<IReadOnlyList<Guid>>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(RecordTaxGroupTransactionCommand request, CancellationToken cancellationToken)
    {
        var group = await dbContext.TaxGroups.Include(g => g.Members).FirstOrDefaultAsync(g => g.Id == request.TaxGroupId, cancellationToken);

        if (group is null || !group.IsActive)
            return Result.Failure<IReadOnlyList<Guid>>(Error.Validation(
                "TaxGroupTransaction.InvalidGroup", $"Tax group must exist and be active (was {(group is null ? "not found" : group.Code)})."));

        if (group.Members.Count == 0)
            return Result.Failure<IReadOnlyList<Guid>>(Error.Validation("TaxGroupTransaction.EmptyGroup", $"Tax group '{group.Code}' has no members yet."));

        var accountByTaxCode = request.MemberAccounts.ToDictionary(m => m.TaxCodeId, m => m.TaxAccountId);
        var orderedMembers = group.Members.OrderBy(m => m.SortOrder).ToList();

        var missing = orderedMembers.Where(m => !accountByTaxCode.ContainsKey(m.TaxCodeId)).ToList();

        if (missing.Count > 0)
        {
            return Result.Failure<IReadOnlyList<Guid>>(Error.Validation(
                "TaxGroupTransaction.MissingMemberAccount", $"A tax account is required for every member of '{group.Code}' -- {missing.Count} member(s) had none specified."));
        }

        var legs = new List<(JournalEntry Entry, TaxTransaction Transaction)>();
        var runningTax = 0m;

        foreach (var member in orderedMembers)
        {
            var taxableBase = member.IsCompound ? request.TaxableAmount + runningTax : request.TaxableAmount;

            var built = await TaxLegRecorder.BuildAsync(
                dbContext, dateTimeProvider,
                new TaxLegRecorder.Request(
                    member.TaxCodeId, request.Direction, request.TransactionDate, taxableBase,
                    request.FiscalPeriodId, accountByTaxCode[member.TaxCodeId], request.OffsetAccountId, request.Description, request.CompanyId),
                cancellationToken);

            if (built.IsFailure)
                return Result.Failure<IReadOnlyList<Guid>>(built.FirstError);

            legs.Add(built.Value);
            runningTax += built.Value.Transaction.TaxAmount;
        }

        foreach (var (entry, transaction) in legs)
        {
            await unitOfWork.Repository<JournalEntry>().AddAsync(entry, cancellationToken);
            await unitOfWork.Repository<TaxTransaction>().AddAsync(transaction, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success<IReadOnlyList<Guid>>(legs.Select(l => l.Transaction.Id).ToList());
    }
}
