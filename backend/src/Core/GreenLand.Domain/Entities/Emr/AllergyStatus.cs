namespace GreenLand.Domain.Entities.Emr;

/// <summary>Never used to delete an allergy row -- only to record its clinical state over time, same as ProblemStatus.</summary>
public enum AllergyStatus
{
    Active = 1,
    Inactive = 2,
    Resolved = 3,
}
