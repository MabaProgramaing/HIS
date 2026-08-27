namespace GreenLand.Application.Features.Hr.Reports;

/// <summary>The Credentialing Reports spec §109 lists.</summary>
public enum CredentialingReportType
{
    ExpiringCredentials = 1,
    ExpiredLicenses = 2,
    MissingCredentials = 3,
    VerificationStatus = 4,
    PrivilegeStatus = 5,
    CredentialCompliance = 6,
    Fppe = 7,
    Oppe = 8
}
