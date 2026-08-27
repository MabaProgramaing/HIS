using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Letters.Commands.AcknowledgeGeneratedLetter;

public sealed class AcknowledgeGeneratedLetterCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<AcknowledgeGeneratedLetterCommand, Result>
{
    public async Task<Result> Handle(AcknowledgeGeneratedLetterCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<GeneratedLetter>();
        var letter = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (letter is null)
            return Result.Failure(Error.NotFound("GeneratedLetter.NotFound", $"Generated letter '{request.Id}' was not found."));

        if (letter.SignedAt is not null)
            return Result.Failure(Error.Conflict("GeneratedLetter.AlreadySigned", "This letter has already been signed."));

        letter.Sign(request.SignedBy, dateTimeProvider.UtcNow);
        repository.Update(letter);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
