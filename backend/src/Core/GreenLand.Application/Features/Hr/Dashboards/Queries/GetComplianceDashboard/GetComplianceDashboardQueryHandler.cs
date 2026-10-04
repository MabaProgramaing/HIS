using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Dashboards.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Dashboards.Queries.GetComplianceDashboard;

/// <summary>
/// Compliance Dashboard (spec §174) -- hospital-wide (no clinical-staff restriction, unlike the Clinical
/// Workforce Dashboard: every figure here reuses the same underlying computations, simply without that
/// dashboard's clinical-only scoping), optionally facility-scoped. Credential Compliance, Training
/// Compliance, License Expirations, and Vaccination Compliance all reuse <see cref="DashboardMetrics"/> --
/// no figure here is recomputed from scratch. Contract Expirations reuses the exact same "active contract,
/// EndDate within N days" condition <c>ContractExpiryNotificationJob</c> already established for spec §102's
/// contract-expiry notification. Work Permit compliance (also listed in spec §174) is omitted: no Work
/// Permit tracking module exists in this build to compute a real number from.
/// </summary>
public sealed class GetComplianceDashboardQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetComplianceDashboardQuery, Result<ComplianceDashboardDto>>
{
    private const int ExpiryDaysAhead = 90;

    public async Task<Result<ComplianceDashboardDto>> Handle(GetComplianceDashboardQuery request, CancellationToken cancellationToken)
    {
        var credentials = await DashboardMetrics.ComputeCredentialComplianceAsync(dbContext, dateTimeProvider, request.FacilityId, cancellationToken);
        var training = await DashboardMetrics.ComputeTrainingComplianceAsync(dbContext, dateTimeProvider, null, request.FacilityId, cancellationToken);
        var vaccinationCompliancePercent = await DashboardMetrics.ComputeVaccinationComplianceAsync(dbContext, request.FacilityId, cancellationToken);

        var licenseExpirations = await DashboardMetrics.ComputeLicenseExpirationCountAsync(
            dbContext, dateTimeProvider, request.FacilityId, ExpiryDaysAhead, cancellationToken);

        var contractExpirations = await ComputeContractExpirationCountAsync(request.FacilityId, cancellationToken);

        return Result.Success(new ComplianceDashboardDto(
            credentials.CompliancePercent, licenseExpirations, training.CompliancePercent,
            vaccinationCompliancePercent, contractExpirations));
    }

    private async Task<int> ComputeContractExpirationCountAsync(Guid? facilityId, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);
        var horizon = today.AddDays(ExpiryDaysAhead);

        var query =
            from c in dbContext.EmploymentContracts.AsNoTracking()
            where c.Status == ContractStatus.Active && c.EndDate != null && c.EndDate >= today && c.EndDate <= horizon
            select c;

        if (facilityId is not null)
        {
            query =
                from c in query
                join e in dbContext.Employees.AsNoTracking() on c.EmployeeId equals e.Id
                join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
                where p.FacilityId == facilityId
                select c;
        }

        return await query.CountAsync(cancellationToken);
    }
}
