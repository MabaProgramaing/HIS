using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.BusinessRules;
using MediatR;

namespace GreenLand.Application.Features.Hr.Rostering.Commands.DetectRosterConflicts;

public sealed class DetectRosterConflictsCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IBusinessRuleEvaluationService businessRuleEvaluationService, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<DetectRosterConflictsCommand, Result<int>>
{
    public Task<Result<int>> Handle(DetectRosterConflictsCommand request, CancellationToken cancellationToken) =>
        RosterConflictDetector.DetectAsync(
            unitOfWork, dbContext, businessRuleEvaluationService, dateTimeProvider, request.RosterPeriodId, cancellationToken);
}
