using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// One entry on the intra-operative anaesthesia timeline (spec §30) -- a drug given, a fluid, an
/// observation, or an incident, each stamped with when it happened. Observations carry the
/// monitored values alongside so the chart reads as a time series, not as prose.
/// </summary>
public sealed class AnaesthesiaEvent : AuditableEntity
{
    public Guid AnaesthesiaRecordId { get; private set; }

    public AnaesthesiaEventType EventType { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public string Description { get; private set; } = null!;

    /// <summary>Set when the event is a drug administration (MedicationDefinition, policy §12).</summary>
    public Guid? MedicationDefinitionId { get; private set; }

    /// <summary>Coded dose (structured-data policy §16): <see cref="DoseValue"/> in <see cref="DoseUnitItemId"/>
    /// ("dose-unit" catalog). <see cref="Dose"/> keeps the text snapshot.</summary>
    public decimal? DoseValue { get; private set; }

    public Guid? DoseUnitItemId { get; private set; }

    public string? Dose { get; private set; }

    /// <summary>Coded route ("route" catalog); <see cref="Route"/> keeps the text snapshot.</summary>
    public Guid? RouteItemId { get; private set; }

    public string? Route { get; private set; }

    public int? HeartRate { get; private set; }

    public int? SystolicBloodPressure { get; private set; }

    public int? DiastolicBloodPressure { get; private set; }

    public decimal? OxygenSaturation { get; private set; }

    private AnaesthesiaEvent()
    {
    }

    public static AnaesthesiaEvent Create(
        Guid anaesthesiaRecordId,
        AnaesthesiaEventType eventType,
        DateTimeOffset occurredAt,
        string description,
        Guid? medicationDefinitionId = null,
        string? dose = null,
        string? route = null,
        int? heartRate = null,
        int? systolicBloodPressure = null,
        int? diastolicBloodPressure = null,
        decimal? oxygenSaturation = null,
        decimal? doseValue = null,
        Guid? doseUnitItemId = null,
        Guid? routeItemId = null)
    {
        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("An event description is required.", nameof(description));

        if (doseValue is <= 0)
            throw new ArgumentException("Dose must be positive.", nameof(doseValue));

        if ((doseValue is null) != (doseUnitItemId is null))
            throw new ArgumentException("A coded dose needs both a value and a unit.", nameof(doseUnitItemId));

        return new AnaesthesiaEvent
        {
            AnaesthesiaRecordId = anaesthesiaRecordId,
            EventType = eventType,
            OccurredAt = occurredAt,
            Description = description.Trim(),
            MedicationDefinitionId = medicationDefinitionId,
            DoseValue = doseValue,
            DoseUnitItemId = doseUnitItemId,
            Dose = string.IsNullOrWhiteSpace(dose) ? null : dose.Trim(),
            RouteItemId = routeItemId,
            Route = string.IsNullOrWhiteSpace(route) ? null : route.Trim(),
            HeartRate = heartRate,
            SystolicBloodPressure = systolicBloodPressure,
            DiastolicBloodPressure = diastolicBloodPressure,
            OxygenSaturation = oxygenSaturation,
        };
    }
}
