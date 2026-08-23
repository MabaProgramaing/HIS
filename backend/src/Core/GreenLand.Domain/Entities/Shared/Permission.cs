using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Shared;

/// <summary>
/// A fixed, seeded catalog entry (e.g. "module:emr"), not created through the API. Roles are
/// assembled from this catalog; nothing yet lets an admin invent arbitrary new permission codes.
/// </summary>
public sealed class Permission : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Description { get; private set; } = null!;

    private Permission()
    {
    }

    public static Permission Create(string code, string description)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Permission code is required.", nameof(code));

        return new Permission
        {
            Code = code.Trim(),
            Description = description
        };
    }
}
