using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Shared;

public sealed class Role : AuditableEntity
{
    public string Name { get; private set; } = null!;

    public string Description { get; private set; } = null!;

    private readonly List<Permission> _permissions = [];

    public IReadOnlyCollection<Permission> Permissions => _permissions;

    private Role()
    {
    }

    public static Role Create(string name, string description)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Role name is required.", nameof(name));

        return new Role
        {
            Name = name.Trim(),
            Description = description
        };
    }

    public void AddPermission(Permission permission)
    {
        if (_permissions.All(p => p.Id != permission.Id))
            _permissions.Add(permission);
    }

    public void RemovePermission(Guid permissionId) => _permissions.RemoveAll(p => p.Id == permissionId);

    public void Update(string name, string description)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Role name is required.", nameof(name));

        Name = name.Trim();
        Description = description;
    }

    public void ReplacePermissions(IEnumerable<Permission> permissions)
    {
        _permissions.Clear();
        _permissions.AddRange(permissions);
    }
}
