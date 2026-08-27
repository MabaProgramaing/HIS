using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Employees.Commands.UpdateEmployeeContactInfo;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Profile;

public sealed record EssUpdateMyContactInfoCommand(
    string? PhoneNumber,
    string? MobileNumber,
    string? PersonalEmail,
    string? WorkEmail,
    string? AddressLine,
    string? City,
    string? Country) : ICommand, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssUpdateMyContactInfoCommandHandler(ICurrentEmployeeResolver employeeResolver, IUnitOfWork unitOfWork)
    : IRequestHandler<EssUpdateMyContactInfoCommand, Result>
{
    public async Task<Result> Handle(EssUpdateMyContactInfoCommand request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure(employeeResult.FirstError);

        var command = new UpdateEmployeeContactInfoCommand(
            employeeResult.Value.Id, request.PhoneNumber, request.MobileNumber, request.PersonalEmail,
            request.WorkEmail, request.AddressLine, request.City, request.Country);

        return await new UpdateEmployeeContactInfoCommandHandler(unitOfWork).Handle(command, cancellationToken);
    }
}
