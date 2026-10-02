namespace GreenLand.Domain.Entities.Billing;

/// <summary>What an additional purchase charge is for (spec §131's cost components, §132's charge list).
/// A fixed catalog rather than admin reference data: each value is a component the spec names, and nothing
/// in posting or allocation branches on anything finer than <see cref="LandedCostTreatment"/>.</summary>
public enum LandedCostChargeType
{
    Shipping = 1,
    Customs = 2,
    Insurance = 3,
    HandlingFee = 4,
    ServiceFee = 5,
}
