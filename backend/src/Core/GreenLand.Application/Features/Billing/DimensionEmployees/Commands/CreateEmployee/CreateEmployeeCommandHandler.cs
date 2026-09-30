using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;

using BillingEmployee = GreenLand.Domain.Entities.Billing.Employee;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.DimensionEmployees.Commands.CreateEmployee;

public sealed class CreateEmployeeCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateEmployeeCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateEmployeeCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var codeTaken = await dbContext.BillingEmployees.AsNoTracking().AnyAsync(x => x.Code == code, cancellationToken);

        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict("DimensionEmployee.CodeTaken", $"Employee code '{code}' is already in use."));

        var entity = BillingEmployee.Create(request.Code, request.Name);

        await unitOfWork.Repository<BillingEmployee>().AddAsync(entity, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(entity.Id);
    }
}
