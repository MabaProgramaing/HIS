namespace GreenLand.Application.Features.Hr.Privileges.DTOs;

public sealed record ClinicalPrivilegeDto(
    Guid Id, string Code, string Name, string? Description, string? Specialty, string? RequiredCredentialCategory, bool IsActive);
