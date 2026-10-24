using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Assessments.Commands.CorrectAssessment;

public sealed class CorrectAssessmentCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CorrectAssessmentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CorrectAssessmentCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var original = await dbContext.Assessments.FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (original is null)
            return Result.Failure<Guid>(EnteredInError.NotFound("Assessment", request.Id));

        var reason = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
            dbContext, request.ReasonItemId, EnteredInError.ReasonCatalog, cancellationToken);
        if (reason.IsFailure)
            return Result.Failure<Guid>(reason.FirstError);

        Assessment correction;

        try
        {
            correction = original.CreateCorrection(userId, request.Score, request.Interpretation, request.Findings, request.Notes);
            original.MarkEnteredInError(userId, dateTimeProvider.UtcNow, request.ReasonItemId, reason.Value);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(EnteredInError.AlreadyWithdrawn(ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Assessment.InvalidFindings", ex.Message));
        }

        var repository = unitOfWork.Repository<Assessment>();
        repository.Update(original);
        await repository.AddAsync(correction, cancellationToken);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException)
        {
            return Result.Failure<Guid>(EnteredInError.AlreadyWithdrawn("This assessment was corrected at the same time by someone else."));
        }

        return Result.Success(correction.Id);
    }
}

public sealed class MarkAssessmentEnteredInErrorCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<MarkAssessmentEnteredInErrorCommand, Result>
{
    public async Task<Result> Handle(MarkAssessmentEnteredInErrorCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var assessment = await dbContext.Assessments.FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (assessment is null)
            return Result.Failure(EnteredInError.NotFound("Assessment", request.Id));

        var reason = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
            dbContext, request.ReasonItemId, EnteredInError.ReasonCatalog, cancellationToken);
        if (reason.IsFailure)
            return Result.Failure(reason.FirstError);

        try
        {
            assessment.MarkEnteredInError(userId, dateTimeProvider.UtcNow, request.ReasonItemId, reason.Value);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(EnteredInError.AlreadyWithdrawn(ex.Message));
        }

        unitOfWork.Repository<Assessment>().Update(assessment);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
