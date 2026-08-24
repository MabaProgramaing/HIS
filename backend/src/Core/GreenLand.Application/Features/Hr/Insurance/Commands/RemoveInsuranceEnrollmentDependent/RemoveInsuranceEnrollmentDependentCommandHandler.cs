using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.RemoveInsuranceEnrollmentDependent;

public sealed class RemoveInsuranceEnrollmentDependentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<RemoveInsuranceEnrollmentDependentCommand, Result>
{
    public async Task<Result> Handle(RemoveInsuranceEnrollmentDependentCommand request, CancellationToken cancellationToken)
    {
        var link = await dbContext.InsuranceEnrollmentDependents
            .FirstOrDefaultAsync(d => d.InsuranceEnrollmentId == request.InsuranceEnrollmentId && d.EmployeeDependentId == request.DependentId, cancellationToken);

        if (link is null)
            return Result.Failure(Error.NotFound("InsuranceEnrollmentDependent.NotFound", "This dependent is not linked to this enrollment."));

        await unitOfWork.Repository<InsuranceEnrollmentDependent>().SoftDeleteAsync(link.Id, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
