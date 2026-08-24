using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Candidates.Commands.AddCandidateEmploymentHistory;

public sealed class AddCandidateEmploymentHistoryCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<AddCandidateEmploymentHistoryCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddCandidateEmploymentHistoryCommand request, CancellationToken cancellationToken)
    {
        var candidateExists = await unitOfWork.Repository<Candidate>().GetByIdAsync(request.CandidateId, cancellationToken) is not null;

        if (!candidateExists)
            return Result.Failure<Guid>(Error.Validation("Candidate.NotFound", $"Candidate '{request.CandidateId}' was not found."));

        var history = CandidateEmploymentHistory.Create(
            request.CandidateId, request.EmployerName, request.JobTitle, request.StartDate, request.EndDate, request.IsCurrent, request.Responsibilities);

        await unitOfWork.Repository<CandidateEmploymentHistory>().AddAsync(history, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(history.Id);
    }
}
