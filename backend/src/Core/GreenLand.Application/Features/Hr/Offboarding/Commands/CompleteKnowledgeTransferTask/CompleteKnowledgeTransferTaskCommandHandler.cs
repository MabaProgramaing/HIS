using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.CompleteKnowledgeTransferTask;

public sealed class CompleteKnowledgeTransferTaskCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CompleteKnowledgeTransferTaskCommand, Result>
{
    public async Task<Result> Handle(CompleteKnowledgeTransferTaskCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<KnowledgeTransferTask>();
        var task = await repository.GetByIdAsync(request.TaskId, cancellationToken);

        if (task is null)
            return Result.Failure(Error.NotFound("KnowledgeTransferTask.NotFound", $"Knowledge transfer task '{request.TaskId}' was not found."));

        if (task.Status != KnowledgeTransferTaskStatus.Pending)
            return Result.Failure(Error.Conflict("KnowledgeTransferTask.NotPending", "Only a pending knowledge transfer task can be completed."));

        task.Complete(dateTimeProvider.UtcNow);
        repository.Update(task);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
