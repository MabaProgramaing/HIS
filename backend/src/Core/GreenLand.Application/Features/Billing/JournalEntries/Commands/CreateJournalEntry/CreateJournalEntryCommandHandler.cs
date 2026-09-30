using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateSystemJournalEntry;
using MediatR;

namespace GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateJournalEntry;

/// <summary>
/// The permission-gated entry point for drafting a journal entry. The rule itself lives in
/// <see cref="CreateSystemJournalEntryCommandHandler"/>, which this supplies with the caller's id as the
/// drafter (HIS-182).
/// </summary>
/// <remarks>
/// Invokes the inner handler directly rather than dispatching
/// <see cref="CreateSystemJournalEntryCommand"/> through <c>ISender</c>: this command is already inside the
/// transaction the pipeline opened for it, and a nested <c>Send</c> would run the pipeline again and begin a
/// second transaction on the same connection, which EF refuses. Permission is carried by this command; the
/// inner one deliberately has none, because the postings that use it have no signed-in caller. Same shape as
/// <c>RequestReservationExpirySweepCommandHandler</c>.
/// </remarks>
public sealed class CreateJournalEntryCommandHandler(
    IRequestHandler<CreateSystemJournalEntryCommand, Result<Guid>> createSystemJournalEntry,
    ICurrentUserService currentUser)
    : IRequestHandler<CreateJournalEntryCommand, Result<Guid>>
{
    public Task<Result<Guid>> Handle(CreateJournalEntryCommand request, CancellationToken cancellationToken) =>
        createSystemJournalEntry.Handle(
            new CreateSystemJournalEntryCommand(
                request.FiscalPeriodId,
                request.EntryDate,
                request.Description,
                request.Lines,
                request.SourceType,
                request.SourceId,
                // The maker half of maker-checker (HIS-157). A hand-written entry always has one; this is
                // the only difference between the two entry points.
                CreatedByUserId: currentUser.UserId),
            cancellationToken);
}
