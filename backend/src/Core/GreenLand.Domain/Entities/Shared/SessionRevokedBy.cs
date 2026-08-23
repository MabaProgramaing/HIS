namespace GreenLand.Domain.Entities.Shared;

public enum SessionRevokedBy
{
    User = 1,
    Admin = 2,
    System = 3,
    ReuseDetected = 4,
    Timeout = 5,
}
