using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Vaccination.Commands.CreateVaccinationRecord;

public sealed class CreateVaccinationRecordCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateVaccinationRecordCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateVaccinationRecordCommand request, CancellationToken cancellationToken)
    {
        var employeeExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.EmployeeId, cancellationToken);

        if (!employeeExists)
            return Result.Failure<Guid>(Error.Validation("VaccinationRecord.InvalidEmployee", "The specified employee does not exist."));

        var record = VaccinationRecord.Create(
            request.EmployeeId, request.VaccineName, request.DoseNumber, request.DateAdministered,
            request.AdministeredBy, request.BatchLotNumber, request.BoosterDueDate, request.Notes);

        await unitOfWork.Repository<VaccinationRecord>().AddAsync(record, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(record.Id);
    }
}
