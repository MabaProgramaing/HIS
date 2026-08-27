using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PolicyDocuments.Commands.SetPolicyDocumentActive;

public sealed class SetPolicyDocumentActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetPolicyDocumentActiveCommand, Result>
{
    public async Task<Result> Handle(SetPolicyDocumentActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PolicyDocument>();
        var document = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (document is null)
            return Result.Failure(Error.NotFound("PolicyDocument.NotFound", $"Policy document '{request.Id}' was not found."));

        if (request.IsActive)
            document.Activate();
        else
            document.Deactivate();

        repository.Update(document);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
