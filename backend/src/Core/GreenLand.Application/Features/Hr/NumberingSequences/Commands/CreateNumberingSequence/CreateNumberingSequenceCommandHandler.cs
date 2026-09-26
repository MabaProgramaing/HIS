using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.NumberingSequences.Commands.CreateNumberingSequence;

public sealed class CreateNumberingSequenceCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateNumberingSequenceCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateNumberingSequenceCommand request, CancellationToken cancellationToken)
    {
        if (request.FacilityId is not null)
        {
            var facilityExists = await dbContext.Facilities.AsNoTracking()
                .AnyAsync(f => f.Id == request.FacilityId, cancellationToken);

            if (!facilityExists)
                return Result.Failure<Guid>(Error.Validation("NumberingSequence.InvalidFacility", "The specified facility does not exist."));
        }

        // A duplicate (FacilityId, SequenceType) pair would make resolution at hire/requisition/batch time
        // ambiguous: NumberingSequenceResolver takes FirstOrDefaultAsync, so the number issued would depend on
        // which row Postgres returned, and both rows would then advance their own NextValue independently.
        //
        // This pre-check is kept, because it answers the ordinary case with a sentence naming company-wide
        // versus facility before any write is attempted -- but it is no longer the only thing enforcing the
        // rule. The note that used to stand here said a DB unique index could not, since Postgres treats a NULL
        // FacilityId as distinct from every other NULL. That premise is true and the conclusion was wrong:
        // NumberingSequenceConfiguration now carries a NULLS NOT DISTINCT unique index (HIS-239), which catches
        // what a read-then-write never can -- two callers both passing this check before either of them saves.
        var duplicateExists = await dbContext.NumberingSequences.AsNoTracking()
            .AnyAsync(s => s.FacilityId == request.FacilityId && s.SequenceType == request.SequenceType, cancellationToken);

        if (duplicateExists)
            return AlreadyExists(request);

        var sequence = NumberingSequence.Create(request.FacilityId, request.SequenceType, request.Prefix, request.Padding, request.StartingValue);

        await unitOfWork.Repository<NumberingSequence>().AddAsync(sequence, cancellationToken);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException)
        {
            // The loser of the race gets the SAME named failure as the caller the pre-check refused, rather
            // than GlobalExceptionHandler's generic 409 Record.DuplicateValue: which of the two mechanisms
            // refused the create is an implementation detail, and a caller should not be able to tell.
            return AlreadyExists(request);
        }

        return Result.Success(sequence.Id);
    }

    /// <summary>One message for both refusals, so the pre-check and the index cannot drift apart.</summary>
    private static Result<Guid> AlreadyExists(CreateNumberingSequenceCommand request) =>
        Result.Failure<Guid>(Error.Conflict(
            "NumberingSequence.AlreadyExists",
            request.FacilityId is null
                ? $"A company-wide numbering sequence for '{request.SequenceType}' already exists."
                : $"A numbering sequence for '{request.SequenceType}' already exists for this facility."));
}
