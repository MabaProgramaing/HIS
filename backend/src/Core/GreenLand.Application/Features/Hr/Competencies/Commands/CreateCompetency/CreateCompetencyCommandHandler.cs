using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Competencies.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Competencies.Commands.CreateCompetency;

public sealed class CreateCompetencyCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreateCompetencyCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateCompetencyCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Competency>();

        var code = request.Code.Trim().ToUpperInvariant();

        var existing = await repository.FirstOrDefaultAsync(new CompetencyByCodeSpec(code), cancellationToken);

        if (existing is not null)
            return Result.Failure<Guid>(Error.Conflict("Competency.CodeTaken", $"Competency code '{code}' is already in use."));

        var competency = Competency.Create(request.Code, request.Name, request.Description, request.Type);

        await repository.AddAsync(competency, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(competency.Id);
    }
}
