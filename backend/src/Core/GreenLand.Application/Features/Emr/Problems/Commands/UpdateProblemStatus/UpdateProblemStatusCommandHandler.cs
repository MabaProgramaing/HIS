using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.Problems.Commands.UpdateProblemStatus;

public sealed class UpdateProblemStatusCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateProblemStatusCommand, Result>
{
    public async Task<Result> Handle(UpdateProblemStatusCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Problem>();

        var problem = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (problem is null)
            return Result.Failure(Error.NotFound("Problem.NotFound", $"Problem '{request.Id}' was not found."));

        try
        {
            problem.ChangeStatus(request.Status, request.ResolvedDate);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("Problem.InvalidStatusChange", ex.Message));
        }

        repository.Update(problem);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
