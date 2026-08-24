using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Credentials.Commands.CreateCredential;

public sealed class CreateCredentialCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateCredentialCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateCredentialCommand request, CancellationToken cancellationToken)
    {
        var employeeExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.EmployeeId, cancellationToken);

        if (!employeeExists)
            return Result.Failure<Guid>(Error.Validation("Credential.InvalidEmployee", "The specified employee does not exist."));

        var credential = Credential.Create(
            request.EmployeeId, request.Category, request.CredentialNumber, request.IssuingAuthority,
            request.IssuingCountry, request.IssueDate, request.ExpiryDate, request.Notes, request.Restrictions);

        await unitOfWork.Repository<Credential>().AddAsync(credential, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(credential.Id);
    }
}
