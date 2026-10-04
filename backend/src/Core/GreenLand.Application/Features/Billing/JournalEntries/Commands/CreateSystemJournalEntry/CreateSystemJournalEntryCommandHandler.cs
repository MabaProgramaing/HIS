using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateJournalEntry;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateSystemJournalEntry;

/// <summary>
/// The drafting path for both entry points (HIS-182): the permission-gated finance endpoint and the
/// postings no person initiates.
///
/// <para>
/// <c>CreateJournalEntryCommandHandler</c> is a delegator that supplies the caller's id as the drafter.
/// The validation itself is <see cref="JournalEntryBuilder"/>, shared with
/// <c>PostSystemJournalEntryCommandHandler</c> and recurring journals, so every entry is built by one set
/// of rules (accounts, currencies, rates, all spec §7 dimensions, configured rounding).
/// </para>
/// </summary>
public sealed class CreateSystemJournalEntryCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CreateSystemJournalEntryCommand, Result<Guid>>
{
    /// <summary>
    /// Named because a caller has to be able to tell "already posted" from every other refusal (HIS-223).
    /// <c>InventoryCostToJournalHandler</c> must mark a duplicate processed, and must NOT mark a genuine
    /// rejection -- that path is deliberately re-drivable, and a duplicate taking it would come back
    /// forever.
    /// </summary>
    public const string DuplicateSourceReferenceErrorCode = JournalEntryBuilder.DuplicateSourceReferenceErrorCode;

    public async Task<Result<Guid>> Handle(CreateSystemJournalEntryCommand request, CancellationToken cancellationToken)
    {
        var unused = await JournalEntryBuilder.EnsureSourceUnusedAsync(
            dbContext, request.SourceType, request.SourceId, cancellationToken);

        if (unused.IsFailure)
            return Result.Failure<Guid>(unused.FirstError);

        var built = await JournalEntryBuilder.BuildAsync(
            dbContext, dateTimeProvider, request.FiscalPeriodId, request.EntryDate, request.Description,
            request.Lines, request.SourceType, request.SourceId, cancellationToken, request.CreatedByUserId);

        if (built.IsFailure)
            return Result.Failure<Guid>(built.FirstError);

        await unitOfWork.Repository<JournalEntry>().AddAsync(built.Value, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(built.Value.Id);
    }
}
