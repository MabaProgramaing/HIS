namespace GreenLand.Domain.Entities.Hr;

/// <summary>Who is allowed to submit an <see cref="HrRequestType"/> (spec §15.3: "allowed initiators").
/// A single fixed role rather than a multi-select set -- every request type this codebase actually has
/// today is submitted by exactly one kind of party, matching this codebase's "fixed fields, never a DSL"
/// precedent already used for <see cref="LeavePolicy"/>/<see cref="PayrollComponent"/>.</summary>
public enum HrRequestInitiator
{
    Employee = 1,
    Manager = 2,
    HrOnly = 3
}
