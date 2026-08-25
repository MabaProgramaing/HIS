using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.GrievanceManagement.Commands.FileGrievance;

/// <summary>
/// <see cref="Grievance.Create"/> throws on an anonymous/employeeId inconsistency -- this handler prechecks
/// the same condition first so a bad request comes back as a validation <see cref="Result"/> rather than an
/// unhandled <see cref="ArgumentException"/>. It also confirms both <see cref="FileGrievanceCommand.EmployeeId"/>
/// and <see cref="FileGrievanceCommand.AgainstEmployeeId"/> reference real employees before creating the
/// grievance, since the entity's factory has no database access to check that itself.
/// </summary>
public sealed class FileGrievanceCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<FileGrievanceCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(FileGrievanceCommand request, CancellationToken cancellationToken)
    {
        if (request.IsAnonymous && request.EmployeeId is not null)
            return Result.Failure<Guid>(Error.Validation("Grievance.AnonymousWithEmployee", "An anonymous grievance cannot carry a filing employee."));

        if (!request.IsAnonymous && (request.EmployeeId is null || request.EmployeeId == Guid.Empty))
            return Result.Failure<Guid>(Error.Validation("Grievance.EmployeeRequired", "A non-anonymous grievance requires the filing employee."));

        if (request.EmployeeId is not null)
        {
            var employeeExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.EmployeeId, cancellationToken);

            if (!employeeExists)
                return Result.Failure<Guid>(Error.Validation("Grievance.InvalidEmployee", "The specified filing employee does not exist."));
        }

        if (request.AgainstEmployeeId is not null)
        {
            var againstEmployeeExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.AgainstEmployeeId, cancellationToken);

            if (!againstEmployeeExists)
                return Result.Failure<Guid>(Error.Validation("Grievance.InvalidAgainstEmployee", "The specified employee the grievance is against does not exist."));
        }

        var grievance = Grievance.Create(
            request.EmployeeId, request.IsAnonymous, request.AgainstEmployeeId, request.Category,
            request.Description, request.FiledDate, request.ConfidentialityLevel);

        await unitOfWork.Repository<Grievance>().AddAsync(grievance, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(grievance.Id);
    }
}
