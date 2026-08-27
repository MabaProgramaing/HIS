using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.Salespeople.Commands.SetSalespersonActive;

public sealed class SetSalespersonActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetSalespersonActiveCommand, Result>
{
    public async Task<Result> Handle(SetSalespersonActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Salesperson>();
        var salesperson = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (salesperson is null)
            return Result.Failure(Error.NotFound("Salesperson.NotFound", $"Salesperson '{request.Id}' was not found."));

        if (request.IsActive)
            salesperson.Reactivate();
        else
            salesperson.Deactivate();

        repository.Update(salesperson);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
