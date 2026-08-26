using GreenLand.Application.Common.Models;
using MediatR;

namespace GreenLand.Application.Features.Hr.Workflows.Runtime.Commands.EvaluateSlaBreaches;

public sealed class EvaluateSlaBreachesCommandHandler(IWorkflowRuntime workflowRuntime)
    : IRequestHandler<EvaluateSlaBreachesCommand, Result<List<Guid>>>
{
    public async Task<Result<List<Guid>>> Handle(EvaluateSlaBreachesCommand request, CancellationToken cancellationToken)
    {
        var escalated = await workflowRuntime.EvaluateSlaBreachesAsync(cancellationToken);

        return Result.Success(escalated.ToList());
    }
}
