namespace GreenLand.Application.Common.Messaging;

/// <summary>
/// Implemented by a command/query to declare the permission code required to execute it.
/// Requests that do not implement this interface pass through AuthorizationBehavior unchecked.
/// </summary>
public interface IRequirePermission
{
    string PermissionCode { get; }
}
