namespace GreenLand.Application.Features.Emr.Immunizations.DTOs;

public sealed record ImmunizationDto(
    Guid Id,
    Guid PatientId,
    Guid? VaccineItemId,
    string VaccineName,
    int? DoseNumber,
    string? Dose,
    Guid? RouteItemId,
    string? Route,
    string? Site,
    decimal? DoseValue,
    Guid? DoseUnitItemId,
    Guid? SiteItemId,
    DateTimeOffset AdministeredAt,
    string? Manufacturer,
    string? BatchNumber,
    Guid ProviderId,
    DateOnly? NextDoseDueOn,
    string? Notes);
