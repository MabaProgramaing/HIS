using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.CustomerGroups.Commands.CreateCustomerGroup;

public sealed class CreateCustomerGroupCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateCustomerGroupCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateCustomerGroupCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        if (await dbContext.CustomerGroups.AsNoTracking().AnyAsync(g => g.Code == code, cancellationToken))
            return Result.Failure<Guid>(Error.Conflict("CustomerGroup.CodeTaken", $"Customer group code '{code}' is already in use."));

        var group = CustomerGroup.Create(request.Code, request.NameEn, request.NameAr);

        await unitOfWork.Repository<CustomerGroup>().AddAsync(group, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(group.Id);
    }
}
