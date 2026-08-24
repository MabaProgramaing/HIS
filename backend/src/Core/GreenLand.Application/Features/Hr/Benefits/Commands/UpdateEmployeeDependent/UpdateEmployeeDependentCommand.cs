using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Benefits.Commands.UpdateEmployeeDependent;

public sealed record UpdateEmployeeDependentCommand(Guid Id, string FullName, DependentRelationship Relationship, DateOnly? DateOfBirth, string? NationalId)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:benefits:write";
}
