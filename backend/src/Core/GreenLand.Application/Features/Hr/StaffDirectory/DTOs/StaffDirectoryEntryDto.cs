namespace GreenLand.Application.Features.Hr.StaffDirectory.DTOs;

/// <summary>Spec §29's own list of what a staff directory may show: name, employee number, job/profession,
/// department, facility, and a business (never personal) contact point. Deliberately excludes everything
/// the spec names as off-limits -- salary, private contact, health, disciplinary, and identity information
/// (national id, passport, date of birth) -- by construction: those fields simply have no property here.</summary>
public sealed record StaffDirectoryEntryDto(
    Guid EmployeeId,
    string EmployeeNumber,
    string FullName,
    string? JobTitle,
    Guid OrgUnitId,
    string OrgUnitName,
    string FacilityName,
    string? WorkEmail);
