using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Benefits.Commands.CreateEmployeeDependent;

public sealed record CreateEmployeeDependentCommand(Guid EmployeeId, string FullName, DependentRelationship Relationship, DateOnly? DateOfBirth, string? NationalId)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:benefits:write";
}
