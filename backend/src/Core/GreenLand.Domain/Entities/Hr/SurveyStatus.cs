namespace GreenLand.Domain.Entities.Hr;

/// <summary>Lifecycle of a <see cref="Survey"/> (spec §199).</summary>
public enum SurveyStatus
{
    Draft = 1,
    Active = 2,
    Closed = 3
}
