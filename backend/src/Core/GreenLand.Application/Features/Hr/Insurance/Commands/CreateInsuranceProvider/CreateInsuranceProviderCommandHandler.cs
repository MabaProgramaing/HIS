using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.CreateInsuranceProvider;

public sealed class CreateInsuranceProviderCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateInsuranceProviderCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateInsuranceProviderCommand request, CancellationToken cancellationToken)
    {
        var codeTaken = await dbContext.InsuranceProviders.AsNoTracking().AnyAsync(p => p.Code == request.Code.Trim().ToUpper(), cancellationToken);

        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict("InsuranceProvider.CodeTaken", $"Provider code '{request.Code}' is already in use."));

        var provider = InsuranceProvider.Create(request.Code, request.Name, request.ContactInfo);

        await unitOfWork.Repository<InsuranceProvider>().AddAsync(provider, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(provider.Id);
    }
}
