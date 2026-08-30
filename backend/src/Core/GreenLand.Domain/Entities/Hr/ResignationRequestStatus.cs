namespace GreenLand.Domain.Entities.Hr;

/// <summary>Stored as a string, so member order/numeric value is display-only.</summary>
public enum ResignationRequestStatus
{
    Submitted = 1,
    Acknowledged = 2,
    Rejected = 3,
    Processed = 4
}
