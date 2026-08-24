using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Letters.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Letters.Commands.CreateLetterTemplate;

public sealed class CreateLetterTemplateCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreateLetterTemplateCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateLetterTemplateCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<LetterTemplate>();

        var code = request.Code.Trim().ToUpperInvariant();

        var existing = await repository.FirstOrDefaultAsync(new LetterTemplateByCodeSpec(code), cancellationToken);

        if (existing is not null)
            return Result.Failure<Guid>(Error.Conflict("LetterTemplate.CodeTaken", $"Letter template code '{code}' is already in use."));

        var template = LetterTemplate.Create(request.Code, request.Name, request.LetterType, request.BodyTemplate);

        await repository.AddAsync(template, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(template.Id);
    }
}
