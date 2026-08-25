using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.SuccessionPlanning.Commands.AddSuccessionCandidate;

public sealed class AddSuccessionCandidateCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<AddSuccessionCandidateCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddSuccessionCandidateCommand request, CancellationToken cancellationToken)
    {
        if (await unitOfWork.Repository<SuccessionPlan>().GetByIdAsync(request.PlanId, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("SuccessionPlan.NotFound", $"Succession plan '{request.PlanId}' was not found."));

        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        var candidate = SuccessionCandidate.Create(
            request.PlanId, request.EmployeeId, request.ReadinessLevel, request.PotentialRating, request.RetentionRisk, request.DevelopmentNeeds);

        await unitOfWork.Repository<SuccessionCandidate>().AddAsync(candidate, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(candidate.Id);
    }
}
