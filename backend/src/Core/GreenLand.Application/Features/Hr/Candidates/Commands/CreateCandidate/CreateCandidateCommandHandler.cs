using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Candidates.Specifications;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Candidates.Commands.CreateCandidate;

public sealed class CreateCandidateCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CreateCandidateCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateCandidateCommand request, CancellationToken cancellationToken)
    {
        if (request.ReferredByEmployeeId is not null)
        {
            var referrerExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.ReferredByEmployeeId, cancellationToken);

            if (!referrerExists)
                return Result.Failure<Guid>(Error.Validation("Candidate.InvalidReferrer", "The specified referring employee does not exist."));
        }

        var repository = unitOfWork.Repository<Candidate>();

        // The last 8 hex characters of a version-7 GUID fall entirely within its random tail bits -- the
        // leading characters are a millisecond timestamp and stay identical for ~65 seconds, which made two
        // candidates created moments apart collide on the exact same number.
        var candidateNumber = $"CAN-{dateTimeProvider.UtcNow:yyyyMMdd}-{Guid.CreateVersion7().ToString()[^8..]}".ToUpperInvariant();

        var existing = await repository.FirstOrDefaultAsync(new CandidateByNumberSpec(candidateNumber), cancellationToken);

        if (existing is not null)
            return Result.Failure<Guid>(Error.Conflict("Candidate.NumberTaken", $"Candidate number '{candidateNumber}' is already in use."));

        var candidate = Candidate.Create(
            candidateNumber,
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
            request.RecruitmentSource,
            request.ReferredByEmployeeId,
            request.Notes);

        await repository.AddAsync(candidate, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(candidate.Id);
    }
}
