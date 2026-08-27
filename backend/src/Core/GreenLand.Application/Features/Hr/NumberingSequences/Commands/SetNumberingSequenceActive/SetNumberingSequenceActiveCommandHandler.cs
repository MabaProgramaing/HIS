using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.NumberingSequences.Commands.SetNumberingSequenceActive;

public sealed class SetNumberingSequenceActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetNumberingSequenceActiveCommand, Result>
{
    public async Task<Result> Handle(SetNumberingSequenceActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<NumberingSequence>();

        var sequence = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (sequence is null)
            return Result.Failure(Error.NotFound("NumberingSequence.NotFound", $"Numbering sequence '{request.Id}' was not found."));

        if (request.IsActive)
            sequence.Activate();
        else
            sequence.Deactivate();

        repository.Update(sequence);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
