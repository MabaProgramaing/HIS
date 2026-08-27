using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Surveys.Commands.SubmitSurveyResponse;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Ess.Surveys;

public sealed record EssSubmitSurveyResponseCommand(Guid SurveyId, IReadOnlyList<SubmitSurveyAnswerInput> Answers)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssSubmitSurveyResponseCommandValidator : AbstractValidator<EssSubmitSurveyResponseCommand>
{
    public EssSubmitSurveyResponseCommandValidator()
    {
        RuleFor(x => x.SurveyId).NotEmpty();
        RuleFor(x => x.Answers).NotEmpty();

        RuleForEach(x => x.Answers).ChildRules(answer =>
        {
            answer.RuleFor(a => a.SurveyQuestionId).NotEmpty();
            answer.RuleFor(a => a.AnswerRating).InclusiveBetween(1, 5).When(a => a.AnswerRating is not null);
        });
    }
}

/// <summary>
/// The normal self-service entry point for answering a survey. Resolves the caller's own identity, then
/// -- critically -- only forwards it to the shared handler when the target survey is NOT anonymous;
/// for an anonymous survey it deliberately passes null even though the caller's real identity is known,
/// so an anonymous respondent never has their answers linked back to them. SubmitSurveyResponseCommandHandler
/// still independently enforces the same rule (see its own doc comment) for callers that bypass this wrapper.
/// </summary>
public sealed class EssSubmitSurveyResponseCommandHandler(
    ICurrentEmployeeResolver employeeResolver, IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<EssSubmitSurveyResponseCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(EssSubmitSurveyResponseCommand request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<Guid>(employeeResult.FirstError);

        var survey = await dbContext.Surveys.AsNoTracking().FirstOrDefaultAsync(s => s.Id == request.SurveyId, cancellationToken);

        if (survey is null)
            return Result.Failure<Guid>(Error.NotFound("Survey.NotFound", $"Survey '{request.SurveyId}' was not found."));

        var respondingEmployeeId = survey.IsAnonymous ? (Guid?)null : employeeResult.Value.Id;

        var command = new SubmitSurveyResponseCommand(request.SurveyId, respondingEmployeeId, request.Answers);

        return await new SubmitSurveyResponseCommandHandler(unitOfWork, dbContext, dateTimeProvider).Handle(command, cancellationToken);
    }
}
