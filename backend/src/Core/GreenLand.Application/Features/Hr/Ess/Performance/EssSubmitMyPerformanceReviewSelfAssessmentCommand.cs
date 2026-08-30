using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Commands.SubmitSelfAssessment;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Performance;

public sealed record EssSubmitMyPerformanceReviewSelfAssessmentCommand(
    Guid ReviewId,
    decimal SelfGoalsScore,
    decimal SelfCompetenciesScore,
    decimal SelfBehaviorScore,
    decimal SelfAttendanceScore,
    string? SelfComments) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssSubmitMyPerformanceReviewSelfAssessmentCommandValidator : AbstractValidator<EssSubmitMyPerformanceReviewSelfAssessmentCommand>
{
    public EssSubmitMyPerformanceReviewSelfAssessmentCommandValidator()
    {
        RuleFor(x => x.SelfGoalsScore).InclusiveBetween(PerformanceReview.MinScore, PerformanceReview.MaxScore);
        RuleFor(x => x.SelfCompetenciesScore).InclusiveBetween(PerformanceReview.MinScore, PerformanceReview.MaxScore);
        RuleFor(x => x.SelfBehaviorScore).InclusiveBetween(PerformanceReview.MinScore, PerformanceReview.MaxScore);
        RuleFor(x => x.SelfAttendanceScore).InclusiveBetween(PerformanceReview.MinScore, PerformanceReview.MaxScore);
        RuleFor(x => x.SelfComments).MaximumLength(2000);
    }
}

public sealed class EssSubmitMyPerformanceReviewSelfAssessmentCommandHandler(ICurrentEmployeeResolver employeeResolver, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<EssSubmitMyPerformanceReviewSelfAssessmentCommand, Result>
{
    public async Task<Result> Handle(EssSubmitMyPerformanceReviewSelfAssessmentCommand request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure(employeeResult.FirstError);

        var review = await unitOfWork.Repository<PerformanceReview>().GetByIdAsync(request.ReviewId, cancellationToken);

        if (review is null)
            return Result.Failure(Error.NotFound("PerformanceReview.NotFound", $"Performance review '{request.ReviewId}' was not found."));

        if (review.EmployeeId != employeeResult.Value.Id)
            return Result.Failure(Error.Forbidden("Ess.NotYourReview", "You can only submit a self-assessment for your own review."));

        var command = new SubmitSelfAssessmentCommand(
            request.ReviewId, request.SelfGoalsScore, request.SelfCompetenciesScore, request.SelfBehaviorScore, request.SelfAttendanceScore,
            request.SelfComments);

        return await new SubmitSelfAssessmentCommandHandler(unitOfWork, dateTimeProvider).Handle(command, cancellationToken);
    }
}
