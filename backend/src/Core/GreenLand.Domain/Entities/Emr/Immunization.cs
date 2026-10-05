using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>Administered vaccine record (spec §48).</summary>
public sealed class Immunization : AuditableEntity
{
    public Guid PatientId { get; private set; }

    /// <summary>Coded vaccine ("vaccine" catalog, policy §16); <see cref="VaccineName"/> keeps the text snapshot.</summary>
    public Guid? VaccineItemId { get; private set; }

    public string VaccineName { get; private set; } = null!;

    public int? DoseNumber { get; private set; }

    /// <summary>Coded dose (policy §16): <see cref="DoseValue"/> in <see cref="DoseUnitItemId"/> ("dose-unit" catalog).
    /// <see cref="Dose"/> keeps the text snapshot, and holds free text only for a dose no unit describes.</summary>
    public decimal? DoseValue { get; private set; }

    public Guid? DoseUnitItemId { get; private set; }

    public string? Dose { get; private set; }

    /// <summary>Coded route ("route" catalog, policy §16); <see cref="Route"/> keeps the text snapshot.</summary>
    public Guid? RouteItemId { get; private set; }

    public string? Route { get; private set; }

    /// <summary>Coded injection site ("anatomical-site" catalog, policy §1); <see cref="Site"/> keeps the text snapshot.</summary>
    public Guid? SiteItemId { get; private set; }

    public string? Site { get; private set; }

    public DateTimeOffset AdministeredAt { get; private set; }

    public string? Manufacturer { get; private set; }

    public string? BatchNumber { get; private set; }

    public Guid ProviderId { get; private set; }

    public DateOnly? NextDoseDueOn { get; private set; }

    public string? Notes { get; private set; }

    private Immunization()
    {
    }

    public static Immunization Create(
        Guid patientId,
        string vaccineName,
        Guid providerId,
        DateTimeOffset administeredAt,
        Guid? vaccineItemId = null,
        int? doseNumber = null,
        string? dose = null,
        Guid? routeItemId = null,
        string? route = null,
        string? site = null,
        string? manufacturer = null,
        string? batchNumber = null,
        DateOnly? nextDoseDueOn = null,
        string? notes = null,
        decimal? doseValue = null,
        Guid? doseUnitItemId = null,
        Guid? siteItemId = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (string.IsNullOrWhiteSpace(vaccineName))
            throw new ArgumentException("Vaccine is required.", nameof(vaccineName));

        if (providerId == Guid.Empty)
            throw new ArgumentException("Provider is required.", nameof(providerId));

        if (doseNumber is < 1)
            throw new ArgumentException("Dose number must be positive.", nameof(doseNumber));

        if (doseValue is <= 0)
            throw new ArgumentException("Dose must be positive.", nameof(doseValue));

        if ((doseValue is null) != (doseUnitItemId is null))
            throw new ArgumentException("A coded dose needs both a value and a unit.", nameof(doseUnitItemId));

        var immunization = new Immunization
        {
            PatientId = patientId,
            VaccineItemId = vaccineItemId,
            VaccineName = vaccineName.Trim(),
            DoseNumber = doseNumber,
            DoseValue = doseValue,
            DoseUnitItemId = doseUnitItemId,
            Dose = string.IsNullOrWhiteSpace(dose) ? null : dose.Trim(),
            RouteItemId = routeItemId,
            Route = string.IsNullOrWhiteSpace(route) ? null : route.Trim(),
            SiteItemId = siteItemId,
            Site = string.IsNullOrWhiteSpace(site) ? null : site.Trim(),
            AdministeredAt = administeredAt,
            Manufacturer = string.IsNullOrWhiteSpace(manufacturer) ? null : manufacturer.Trim(),
            BatchNumber = string.IsNullOrWhiteSpace(batchNumber) ? null : batchNumber.Trim(),
            ProviderId = providerId,
            NextDoseDueOn = nextDoseDueOn,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };

        immunization.AddDomainEvent(new ImmunizationRecordedDomainEvent(immunization.Id, immunization.PatientId, immunization.VaccineName));

        return immunization;
    }
}
