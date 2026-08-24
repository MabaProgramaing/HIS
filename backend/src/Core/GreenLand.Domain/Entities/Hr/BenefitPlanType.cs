namespace GreenLand.Domain.Entities.Hr;

/// <summary>Spec §61's benefit catalog. Medical/Life/Family Insurance are deliberately excluded here --
/// spec §62 tracks those separately, with richer fields (provider, policy, card number) generic benefits
/// don't need; see <see cref="InsurancePlan"/>.</summary>
public enum BenefitPlanType
{
    Transportation,
    Housing,
    Meals,
    Mobile,
    Education,
    EmployeeDiscount,
    Wellness,
    Retirement,
    Pension
}
