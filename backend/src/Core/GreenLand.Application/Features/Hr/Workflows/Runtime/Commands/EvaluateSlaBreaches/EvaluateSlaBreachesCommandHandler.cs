using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;

namespace GreenLand.Application.Features.Hr.Workflows.Runtime.Commands.EvaluateSlaBreaches;

public sealed class EvaluateSlaBreachesCommandHandler(IWorkflowRuntime workflowRuntime, IUnitOfWork unitOfWork)
    : IRequestHandler<EvaluateSlaBreachesCommand, Result<List<Guid>>>
{
    public async Task<Result<List<Guid>>> Handle(EvaluateSlaBreachesCommand request, CancellationToken cancellationToken)
    {
        var escalated = await workflowRuntime.EvaluateSlaBreachesAsync(cancellationToken);

        if (escalated.Count > 0)
            await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(escalated.ToList());
    }
}
