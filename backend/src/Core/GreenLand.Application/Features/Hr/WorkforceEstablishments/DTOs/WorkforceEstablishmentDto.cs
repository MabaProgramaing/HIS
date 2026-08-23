namespace GreenLand.Application.Features.Hr.WorkforceEstablishments.DTOs;

public sealed record WorkforceEstablishmentDto(
    Guid Id,
    Guid FacilityId,
    string FacilityName,
    Guid OrgUnitId,
    string OrgUnitName,
    Guid JobId,
    string JobName,
    int ApprovedHeadcount,
    int FilledHeadcount,
    decimal? BudgetedSalaryTotal,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    bool IsActive,
    DateTimeOffset CreatedAt);
