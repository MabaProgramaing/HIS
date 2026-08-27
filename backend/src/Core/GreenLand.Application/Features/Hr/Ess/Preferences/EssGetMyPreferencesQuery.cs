using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.EmployeePreferences;
using GreenLand.Application.Features.Hr.EmployeePreferences.DTOs;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Preferences;

public sealed record EssGetMyPreferencesQuery : IQuery<Result<EmployeePreferenceDto>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssGetMyPreferencesQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<EssGetMyPreferencesQuery, Result<EmployeePreferenceDto>>
{
    public async Task<Result<EmployeePreferenceDto>> Handle(EssGetMyPreferencesQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<EmployeePreferenceDto>(employeeResult.FirstError);

        var results = await EmployeePreferenceReader.GetForEmployeesAsync(dbContext, [employeeResult.Value.Id], cancellationToken);

        return Result.Success(results[0]);
    }
}
