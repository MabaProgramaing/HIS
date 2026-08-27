using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.FiscalPeriods.DTOs;

public sealed record FiscalPeriodDto(
    Guid Id, Guid FiscalYearId, string Name, DateOnly StartDate, DateOnly EndDate, FiscalPeriodStatus Status);
