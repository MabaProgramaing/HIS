using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Candidates.Commands.SetCandidateBlacklisted;

public sealed class SetCandidateBlacklistedCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetCandidateBlacklistedCommand, Result>
{
    public async Task<Result> Handle(SetCandidateBlacklistedCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Candidate>();

        var candidate = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (candidate is null)
            return Result.Failure(Error.NotFound("Candidate.NotFound", $"Candidate '{request.Id}' was not found."));

        candidate.SetBlacklisted(request.Blacklisted, request.Reason);

        repository.Update(candidate);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
