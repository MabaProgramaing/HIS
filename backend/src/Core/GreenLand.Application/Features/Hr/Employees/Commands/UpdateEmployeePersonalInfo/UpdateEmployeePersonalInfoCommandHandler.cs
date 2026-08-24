using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Employees.Commands.UpdateEmployeePersonalInfo;

public sealed class UpdateEmployeePersonalInfoCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<UpdateEmployeePersonalInfoCommand, Result>
{
    public async Task<Result> Handle(UpdateEmployeePersonalInfoCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Employee>();

        var employee = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (employee is null)
            return Result.Failure(Error.NotFound("Employee.NotFound", $"Employee '{request.Id}' was not found."));

        if (!string.IsNullOrWhiteSpace(request.NationalId))
        {
            var nationalIdTaken = await dbContext.Employees.AsNoTracking()
                .AnyAsync(e => e.Id != request.Id && e.NationalId == request.NationalId, cancellationToken);

            if (nationalIdTaken)
                return Result.Failure(Error.Conflict("Employee.NationalIdTaken", "An employee with this national ID already exists."));
        }

        employee.UpdatePersonalInfo(
            PersonName.Create(request.FirstName, request.LastName, request.MiddleName),
            request.Gender,
            request.DateOfBirth,
            request.ArabicFullName,
            request.PreferredName,
            request.Nationality,
            request.NationalId,
            request.PassportNumber,
            request.MaritalStatus);

        repository.Update(employee);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
