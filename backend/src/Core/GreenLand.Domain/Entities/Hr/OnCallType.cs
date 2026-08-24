namespace GreenLand.Domain.Entities.Hr;

/// <summary>Spec §43's on-call categories.</summary>
public enum OnCallType
{
    Primary = 1,
    Secondary = 2,
    Backup = 3,
    Home = 4,
    Hospital = 5
}
