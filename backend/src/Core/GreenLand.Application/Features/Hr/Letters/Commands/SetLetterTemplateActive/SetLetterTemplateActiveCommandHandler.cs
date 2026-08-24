using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Letters.Commands.SetLetterTemplateActive;

public sealed class SetLetterTemplateActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetLetterTemplateActiveCommand, Result>
{
    public async Task<Result> Handle(SetLetterTemplateActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<LetterTemplate>();

        var template = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (template is null)
            return Result.Failure(Error.NotFound("LetterTemplate.NotFound", $"Letter template '{request.Id}' was not found."));

        if (request.IsActive)
            template.Activate();
        else
            template.Deactivate();

        repository.Update(template);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
