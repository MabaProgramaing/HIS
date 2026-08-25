using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Training.DTOs;
using GreenLand.Application.Features.Hr.Training.Enrollments.Queries.ListEnrollments;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Training;

public sealed record EssListMyTrainingQuery(TrainingEnrollmentStatus? Status = null, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<TrainingEnrollmentDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssListMyTrainingQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<EssListMyTrainingQuery, Result<PagedResult<TrainingEnrollmentDto>>>
{
    public async Task<Result<PagedResult<TrainingEnrollmentDto>>> Handle(EssListMyTrainingQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<PagedResult<TrainingEnrollmentDto>>(employeeResult.FirstError);

        var query = new ListEnrollmentsQuery(
            null, employeeResult.Value.Id, request.Status, Math.Max(1, request.PageNumber), Math.Clamp(request.PageSize, 1, 100));

        return await new ListEnrollmentsQueryHandler(dbContext).Handle(query, cancellationToken);
    }
}
