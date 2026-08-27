using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Committees.Commands.CreateCommittee;

public sealed class CreateCommitteeCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreateCommitteeCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateCommitteeCommand request, CancellationToken cancellationToken)
    {
        var committee = Committee.Create(request.Name, request.Description);

        await unitOfWork.Repository<Committee>().AddAsync(committee, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(committee.Id);
    }
}
