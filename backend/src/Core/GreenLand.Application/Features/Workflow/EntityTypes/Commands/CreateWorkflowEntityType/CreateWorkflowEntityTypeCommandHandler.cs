using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Workflow;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.EntityTypes.Commands.CreateWorkflowEntityType;

public sealed class CreateWorkflowEntityTypeCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext)
    : IRequestHandler<CreateWorkflowEntityTypeCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateWorkflowEntityTypeCommand request, CancellationToken cancellationToken)
    {
        var sourceModule = request.SourceModule.Trim().ToLowerInvariant();
        var code = request.Code.Trim();

        var exists = await dbContext.WorkflowEntityTypes.AsNoTracking()
            .AnyAsync(t => t.SourceModule == sourceModule && t.Code == code, cancellationToken);
        if (exists)
            return Result.Failure<Guid>(Error.Conflict(
                "WorkflowEntityType.Exists", $"Entity type '{sourceModule}/{code}' already exists."));

        var entityType = WorkflowEntityType.Create(sourceModule, code, request.DisplayName);
        await unitOfWork.Repository<WorkflowEntityType>().AddAsync(entityType, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(entityType.Id);
    }
}
