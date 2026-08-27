using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Privileges;

/// <summary>Hr's implementation of <see cref="IPhysicianClinicalStatusProvider"/> -- the real,
/// in-process fulfilment of spec §131/§132's HIS/EMR integration example.</summary>
public sealed class PhysicianClinicalStatusProvider(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IPhysicianClinicalStatusProvider
{
    public async Task<PhysicianClinicalStatus?> GetAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        var employee = await dbContext.Employees.AsNoTracking()
            .Where(e => e.Id == employeeId)
            .Select(e => new { e.Id, FirstName = e.Name.FirstName, LastName = e.Name.LastName, e.EmploymentStatus, e.IsActive })
            .FirstOrDefaultAsync(cancellationToken);

        if (employee is null)
            return null;

        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime);

        var grants = await (
            from h in dbContext.PrivilegeHistories.AsNoTracking()
            where h.EmployeeId == employeeId
            join p in dbContext.ClinicalPrivileges.AsNoTracking() on h.ClinicalPrivilegeId equals p.Id
            select new
            {
                PrivilegeHistoryId = h.Id,
                ClinicalPrivilegeId = h.ClinicalPrivilegeId,
                ClinicalPrivilegeName = p.Name,
                Specialty = p.Specialty,
                h.Status,
                h.EffectiveFrom,
                h.EffectiveTo
            })
            .ToListAsync(cancellationToken);

        var privileges = grants
            .Select(g => new PhysicianPrivilegeStatus(
                g.PrivilegeHistoryId,
                g.ClinicalPrivilegeId,
                g.ClinicalPrivilegeName,
                g.Specialty,
                EffectiveStatus(g.Status, g.EffectiveTo, today).ToString(),
                g.EffectiveFrom,
                g.EffectiveTo))
            .ToList();

        var specialties = privileges
            .Where(p => p.Status == nameof(PrivilegeGrantStatus.Active) && !string.IsNullOrWhiteSpace(p.Specialty))
            .Select(p => p.Specialty!)
            .Distinct()
            .OrderBy(s => s)
            .ToList();

        return new PhysicianClinicalStatus(
            employee.Id,
            $"{employee.FirstName} {employee.LastName}",
            employee.EmploymentStatus.ToString(),
            employee.IsActive,
            specialties,
            privileges);
    }

    /// <summary>An Active grant whose EffectiveTo has already passed is reported as Expired even though
    /// nothing currently flips the stored column -- see the type doc on <see cref="PhysicianPrivilegeStatus"/>.</summary>
    private static PrivilegeGrantStatus EffectiveStatus(PrivilegeGrantStatus status, DateOnly? effectiveTo, DateOnly today) =>
        status == PrivilegeGrantStatus.Active && effectiveTo is not null && effectiveTo < today
            ? PrivilegeGrantStatus.Expired
            : status;
}
