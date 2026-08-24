using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Letters.Commands.UpdateLetterTemplate;

public sealed class UpdateLetterTemplateCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateLetterTemplateCommand, Result>
{
    public async Task<Result> Handle(UpdateLetterTemplateCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<LetterTemplate>();

        var template = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (template is null)
            return Result.Failure(Error.NotFound("LetterTemplate.NotFound", $"Letter template '{request.Id}' was not found."));

        template.Update(request.Name, request.LetterType, request.BodyTemplate);

        repository.Update(template);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
