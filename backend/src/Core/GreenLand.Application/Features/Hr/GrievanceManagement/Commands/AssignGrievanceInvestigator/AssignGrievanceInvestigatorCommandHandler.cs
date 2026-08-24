using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.GrievanceManagement.Commands.AssignGrievanceInvestigator;

public sealed class AssignGrievanceInvestigatorCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<AssignGrievanceInvestigatorCommand, Result>
{
    public async Task<Result> Handle(AssignGrievanceInvestigatorCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Grievance>();
        var grievance = await repository.GetByIdAsync(request.GrievanceId, cancellationToken);

        if (grievance is null)
            return Result.Failure(Error.NotFound("Grievance.NotFound", $"Grievance '{request.GrievanceId}' was not found."));

        if (grievance.Status != GrievanceStatus.Filed)
            return Result.Failure(Error.Conflict("Grievance.NotFiled", "Only a filed grievance can be assigned an investigator."));

        var investigatorExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.InvestigatorId, cancellationToken);

        if (!investigatorExists)
            return Result.Failure(Error.Validation("Grievance.InvalidInvestigator", "The specified investigator does not exist."));

        grievance.AssignInvestigator(request.InvestigatorId, request.SlaDueDate);
        repository.Update(grievance);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
