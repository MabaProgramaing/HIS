namespace GreenLand.Domain.Entities.Emr;

/// <summary>Order-set lifecycle (spec §58). A published set is immutable; changes raise a new version.</summary>
public enum OrderSetStatus
{
    Draft = 1,
    Published = 2,
    Retired = 3,
}
