namespace GreenLand.Application.Features.Hr.Candidates.DTOs;

/// <summary>An AI-extracted draft (spec §160 "CV Parsing" / "Candidate Skill Extraction") shaped to match the
/// same three free-text fields <see cref="Commands.UpdateCandidate.UpdateCandidateCommand"/> already accepts --
/// the frontend feeds this into the existing candidate edit form for review before saving through the
/// existing, unrelated update command. The AI never writes a Candidate record directly.</summary>
public sealed record CandidateCvExtractionDto(string? SkillsSummary, string? LicensesSummary, string? CertificationsSummary);
