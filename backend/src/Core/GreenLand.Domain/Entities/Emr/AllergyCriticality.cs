namespace GreenLand.Domain.Entities.Emr;

/// <summary>Ordered Low &lt; UnableToAssess &lt; High so a descending sort surfaces the most critical allergies first (spec §20).</summary>
public enum AllergyCriticality
{
    Low = 1,
    UnableToAssess = 2,
    High = 3,
}
