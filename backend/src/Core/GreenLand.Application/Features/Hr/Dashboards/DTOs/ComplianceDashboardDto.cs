namespace GreenLand.Application.Features.Hr.Dashboards.DTOs;

/// <summary>The Compliance Dashboard (spec §174) -- a hospital-wide (optionally facility-scoped) snapshot,
/// unlike the Clinical Workforce Dashboard's clinical-staff scoping. See
/// <see cref="Queries.GetComplianceDashboard.GetComplianceDashboardQueryHandler"/> for exactly how each
/// figure is derived and which existing calculator it reuses. Work Permit compliance (also listed in spec
/// §174) is omitted: this build has no Work Permit tracking module to compute a real number from.</summary>
public sealed record ComplianceDashboardDto(
    decimal? CredentialCompliancePercent,
    int LicenseExpirationsNext90Days,
    decimal? TrainingCompliancePercent,
    decimal? VaccinationCompliancePercent,
    int ContractExpirationsNext90Days);
