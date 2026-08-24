using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;
using MediatR;

namespace GreenLand.Application.Features.Hr.Candidates.Commands.UpdateCandidate;

public sealed class UpdateCandidateCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateCandidateCommand, Result>
{
    public async Task<Result> Handle(UpdateCandidateCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Candidate>();

        var candidate = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (candidate is null)
            return Result.Failure(Error.NotFound("Candidate.NotFound", $"Candidate '{request.Id}' was not found."));

        candidate.UpdateProfile(
            PersonName.Create(request.FirstName, request.LastName, request.MiddleName),
            request.Email,
            request.Phone,
            request.DateOfBirth,
            request.Gender,
            request.Nationality,
            request.NationalId,
            request.PassportNumber,
            request.CurrentEmployer,
            request.CurrentJobTitle,
            request.CurrentSalary,
            request.ExpectedSalary,
            request.NoticePeriodDays,
            request.AvailabilityDate,
            request.Specialty,
            request.SkillsSummary,
            request.LicensesSummary,
            request.CertificationsSummary,
            request.Notes);

        repository.Update(candidate);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
