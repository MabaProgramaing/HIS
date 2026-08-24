using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Employees.Commands.UpdateEmployeeContactInfo;

public sealed class UpdateEmployeeContactInfoCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateEmployeeContactInfoCommand, Result>
{
    public async Task<Result> Handle(UpdateEmployeeContactInfoCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Employee>();

        var employee = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (employee is null)
            return Result.Failure(Error.NotFound("Employee.NotFound", $"Employee '{request.Id}' was not found."));

        employee.UpdateContactInfo(
            request.PhoneNumber,
            request.MobileNumber,
            request.PersonalEmail,
            request.WorkEmail,
            request.AddressLine,
            request.City,
            request.Country);

        repository.Update(employee);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
