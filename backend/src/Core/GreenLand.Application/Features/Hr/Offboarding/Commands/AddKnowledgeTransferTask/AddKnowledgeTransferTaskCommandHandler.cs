using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.AddKnowledgeTransferTask;

public sealed class AddKnowledgeTransferTaskCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<AddKnowledgeTransferTaskCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddKnowledgeTransferTaskCommand request, CancellationToken cancellationToken)
    {
        var offboardingCase = await unitOfWork.Repository<OffboardingCase>().GetByIdAsync(request.CaseId, cancellationToken);

        if (offboardingCase is null)
            return Result.Failure<Guid>(Error.NotFound("OffboardingCase.NotFound", $"Offboarding case '{request.CaseId}' was not found."));

        if (offboardingCase.Status == OffboardingCaseStatus.Closed)
            return Result.Failure<Guid>(Error.Conflict("OffboardingCase.Closed", "Cannot add a knowledge transfer task on a closed case."));

        if (request.SuccessorEmployeeId is not null
            && await unitOfWork.Repository<Employee>().GetByIdAsync(request.SuccessorEmployeeId.Value, cancellationToken) is null)
        {
            return Result.Failure<Guid>(Error.Validation("Employee.NotFound", $"Employee '{request.SuccessorEmployeeId}' was not found."));
        }

        var task = KnowledgeTransferTask.Create(request.CaseId, request.Description, request.SuccessorEmployeeId, request.DueDate);

        await unitOfWork.Repository<KnowledgeTransferTask>().AddAsync(task, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(task.Id);
    }
}
