namespace GreenLand.Application.Features.Emr.Problems.DTOs;

public sealed record ProblemDto(
    Guid Id,
    Guid PatientId,
    Guid? EncounterId,
    string Description,
    string? CodeSystem,
    string? Code,
    string? CodeDisplay,
    string Status,
    string Chronicity,
    string Certainty,
    DateOnly? OnsetDate,
    DateOnly? ResolvedDate,
    string? Notes,
    DateTimeOffset CreatedAt,
    Guid? DiagnosisDefinitionId = null);
