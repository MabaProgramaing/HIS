namespace GreenLand.Domain.Entities.Hr;

/// <summary>The fixed set of salary increase reasons spec §60 lists (Annual Salary Review folds into
/// whichever of these actually drove it -- the spec never defines it as a distinct reason code of its
/// own).</summary>
public enum CompensationChangeType
{
    Merit,
    Promotion,
    MarketAdjustment,
    CostOfLivingAdjustment,
    Retention
}
