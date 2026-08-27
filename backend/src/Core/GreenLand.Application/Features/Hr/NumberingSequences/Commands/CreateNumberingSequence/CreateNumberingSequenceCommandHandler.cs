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
        // ambiguous -- checked here rather than left to a DB unique index, since Postgres treats a NULL
        // FacilityId as distinct from every other NULL (see NumberingSequenceConfiguration's own note).
        var duplicateExists = await dbContext.NumberingSequences.AsNoTracking()
            .AnyAsync(s => s.FacilityId == request.FacilityId && s.SequenceType == request.SequenceType, cancellationToken);

        if (duplicateExists)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "NumberingSequence.AlreadyExists",
                request.FacilityId is null
                    ? $"A company-wide numbering sequence for '{request.SequenceType}' already exists."
                    : $"A numbering sequence for '{request.SequenceType}' already exists for this facility."));
        }

        var sequence = NumberingSequence.Create(request.FacilityId, request.SequenceType, request.Prefix, request.Padding, request.StartingValue);

        await unitOfWork.Repository<NumberingSequence>().AddAsync(sequence, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(sequence.Id);
    }
}
