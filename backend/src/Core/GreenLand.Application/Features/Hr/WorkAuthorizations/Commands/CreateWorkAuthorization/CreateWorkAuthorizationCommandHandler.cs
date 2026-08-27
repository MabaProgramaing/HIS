using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.WorkAuthorizations.Commands.CreateWorkAuthorization;

public sealed class CreateWorkAuthorizationCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateWorkAuthorizationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateWorkAuthorizationCommand request, CancellationToken cancellationToken)
    {
        var employeeExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.EmployeeId, cancellationToken);

        if (!employeeExists)
            return Result.Failure<Guid>(Error.Validation("WorkAuthorization.InvalidEmployee", "The specified employee does not exist."));

        var workAuthorization = WorkAuthorization.Create(
            request.EmployeeId, request.AuthorizationType, request.DocumentNumber, request.IssuingAuthority,
            request.SponsorName, request.IssueDate, request.ExpirationDate, request.Notes);

        await unitOfWork.Repository<WorkAuthorization>().AddAsync(workAuthorization, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(workAuthorization.Id);
    }
}
