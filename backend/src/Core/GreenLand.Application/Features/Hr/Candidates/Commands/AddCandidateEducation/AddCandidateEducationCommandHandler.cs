using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Candidates.Commands.AddCandidateEducation;

public sealed class AddCandidateEducationCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<AddCandidateEducationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddCandidateEducationCommand request, CancellationToken cancellationToken)
    {
        var candidateExists = await unitOfWork.Repository<Candidate>().GetByIdAsync(request.CandidateId, cancellationToken) is not null;

        if (!candidateExists)
            return Result.Failure<Guid>(Error.Validation("Candidate.NotFound", $"Candidate '{request.CandidateId}' was not found."));

        var education = CandidateEducation.Create(
            request.CandidateId, request.Institution, request.Degree, request.FieldOfStudy, request.StartYear, request.EndYear, request.GradeOrGpa);

        await unitOfWork.Repository<CandidateEducation>().AddAsync(education, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(education.Id);
    }
}
