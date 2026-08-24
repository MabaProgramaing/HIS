using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Employees.Commands.UpdateEmployeeBankingInfo;

public sealed class UpdateEmployeeBankingInfoCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateEmployeeBankingInfoCommand, Result>
{
    public async Task<Result> Handle(UpdateEmployeeBankingInfoCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Employee>();
        var employee = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (employee is null)
            return Result.Failure(Error.NotFound("Employee.NotFound", $"Employee '{request.Id}' was not found."));

        employee.UpdateBankingInfo(request.BankName, request.BankAccountNumber, request.Iban);

        repository.Update(employee);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
