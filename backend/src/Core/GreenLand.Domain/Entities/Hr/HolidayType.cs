namespace GreenLand.Domain.Entities.Hr;

/// <summary>Spec §105's holiday categories. <see cref="Replacement"/> is the day off granted in lieu of a
/// holiday that fell on a weekend/non-working day -- created as an ordinary <see cref="PublicHoliday"/> row
/// like any other category, not a separate linked structure, since nothing in this codebase consumes a
/// replacement-to-original link.</summary>
public enum HolidayType
{
    Public = 1,
    Company = 2,
    Facility = 3,
    Religious = 4,
    Custom = 5,
    Replacement = 6
}
