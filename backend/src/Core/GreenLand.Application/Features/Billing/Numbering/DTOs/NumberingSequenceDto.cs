using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Numbering.DTOs;

public sealed record NumberingSequenceDto(
    Guid Id,
    NumberingDocumentType DocumentType,
    Guid FiscalYearId,
    string YearLabel,
    string Prefix,
    int NextValue,
    int Padding,
    bool IsActive);
