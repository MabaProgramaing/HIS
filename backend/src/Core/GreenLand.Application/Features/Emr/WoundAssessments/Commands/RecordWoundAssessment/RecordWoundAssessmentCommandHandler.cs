using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.WoundAssessments.Commands.RecordWoundAssessment;

public sealed class RecordWoundAssessmentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordWoundAssessmentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordWoundAssessmentCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var patientExists = await dbContext.Patients.AsNoTracking().AnyAsync(p => p.Id == request.PatientId, cancellationToken);

        if (!patientExists)
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        WoundAssessment assessment;

        try
        {
            assessment = WoundAssessment.Create(
                request.PatientId,
                request.Location,
                request.WoundType,
                currentUser.UserId.Value,
                dateTimeProvider.UtcNow,
                request.EncounterId,
                request.AnatomicalStructureId,
                request.Laterality,
                request.LengthCm,
                request.WidthCm,
                request.DepthCm,
                request.Stage,
                request.Appearance,
                request.Exudate,
                request.Odor,
                request.SurroundingSkin,
                request.Pain,
                request.Treatment,
                request.Dressing,
                request.FollowUpDate);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("WoundAssessment.InvalidRequest", ex.Message));
        }

        var repository = unitOfWork.Repository<WoundAssessment>();
        await repository.AddAsync(assessment, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(assessment.Id);
    }
}
