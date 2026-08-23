using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.WorkforceEstablishments.Commands.UpdateWorkforceEstablishment;

public sealed class UpdateWorkforceEstablishmentCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateWorkforceEstablishmentCommand, Result>
{
    public async Task<Result> Handle(UpdateWorkforceEstablishmentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<WorkforceEstablishment>();

        var establishment = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (establishment is null)
            return Result.Failure(Error.NotFound("WorkforceEstablishment.NotFound", $"Workforce establishment '{request.Id}' was not found."));

        establishment.Update(request.ApprovedHeadcount, request.BudgetedSalaryTotal, request.EffectiveFrom, request.EffectiveTo);

        repository.Update(establishment);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
