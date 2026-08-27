using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.FiscalYears.DTOs;

public sealed record FiscalYearDto(
    Guid Id, string Code, string Name, DateOnly StartDate, DateOnly EndDate, FiscalYearStatus Status);
