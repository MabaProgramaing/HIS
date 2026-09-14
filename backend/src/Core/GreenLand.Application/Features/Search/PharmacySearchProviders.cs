using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Pharmacy;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Search;

/// <summary>
/// Pharmacy's contribution to the palette (HIS-063): medications by code or generic name, open orders
/// by the patient's MRN or the ordered text, and patients by MRN or surname straight to their
/// medication profile. Orders are facility-scoped through the pharmacy location that took them, with
/// unrouted orders visible everywhere -- the same reading as the queue board.
/// </summary>
internal static class PharmacySearch
{
    internal const string Module = "pharmacy";
}

public sealed class MedicationSearchProvider(IApplicationDbContext dbContext) : ISearchProvider
{
    public string Module => PharmacySearch.Module;

    public string Type => "medication";

    public string PermissionCode => "pharmacy:medications:read";

    public async Task<IReadOnlyList<SearchHitDto>> SearchAsync(string term, Guid? facilityId, int limit, CancellationToken cancellationToken)
    {
        var pattern = SearchScoring.Pattern(term);

        var rows = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => EF.Functions.Like(c.Code.ToLower(), pattern, "\\")
                        || EF.Functions.Like(c.GenericNameEn.ToLower(), pattern, "\\")
                        || (c.GenericNameAr != null && EF.Functions.Like(c.GenericNameAr.ToLower(), pattern, "\\")))
            .OrderByDescending(c => c.IsActive)
            .Take(limit * 3)
            .Select(c => new { c.Id, c.Code, c.GenericNameEn, c.GenericNameAr, c.StrengthDisplay, c.IsActive, c.IsControlled })
            .ToListAsync(cancellationToken);

        return rows.Select(c => new SearchHitDto(
            Type, c.Id, $"{c.Code} — {c.GenericNameEn}" + (c.StrengthDisplay is null ? "" : $" {c.StrengthDisplay}"),
            c.IsActive ? (c.IsControlled ? "Controlled" : c.GenericNameAr) : "Inactive",
            $"/pharmacy/medications/{c.Id}",
            SearchScoring.Score(term, c.Code, c.GenericNameEn, c.GenericNameAr) - (c.IsActive ? 0 : 5))).ToList();
    }
}

public sealed class PharmacyOrderSearchProvider(IApplicationDbContext dbContext) : ISearchProvider
{
    public string Module => PharmacySearch.Module;

    public string Type => "pharmacy-order";

    public string PermissionCode => "pharmacy:orders:read";

    public async Task<IReadOnlyList<SearchHitDto>> SearchAsync(string term, Guid? facilityId, int limit, CancellationToken cancellationToken)
    {
        var pattern = SearchScoring.Pattern(term);

        var orders = dbContext.PharmacyOrders.AsNoTracking()
            .Where(o => o.Status != PharmacyOrderStatus.Cancelled && o.Status != PharmacyOrderStatus.Rejected && o.Status != PharmacyOrderStatus.Dispensed)
            .Where(o => EF.Functions.Like(o.MedicationDisplay.ToLower(), pattern, "\\")
                        || dbContext.Patients.Any(p => p.Id == o.PatientId && EF.Functions.Like(p.Mrn.ToLower(), pattern, "\\")));

        if (facilityId is { } id)
        {
            var locationIds = dbContext.PharmacyLocations
                .Where(l => dbContext.Warehouses.Any(w => w.Id == l.WarehouseId && w.FacilityId == id))
                .Select(l => (Guid?)l.Id);
            orders = orders.Where(o => o.PharmacyLocationId == null || locationIds.Contains(o.PharmacyLocationId));
        }

        var rows = await orders
            .Take(limit * 3)
            .Select(o => new
            {
                o.Id,
                o.MedicationDisplay,
                o.Status,
                o.Priority,
                Patient = dbContext.Patients.Where(p => p.Id == o.PatientId)
                    .Select(p => new { p.Mrn, p.Name.FirstName, p.Name.LastName }).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        return rows.Select(o => new SearchHitDto(
            Type, o.Id, $"{o.Patient?.FirstName} {o.Patient?.LastName} — {o.MedicationDisplay}".Trim(),
            $"{o.Patient?.Mrn} · {o.Priority} · {o.Status}",
            $"/pharmacy/queue/{o.Id}",
            SearchScoring.Score(term, o.Patient?.Mrn, o.MedicationDisplay))).ToList();
    }
}

public sealed class PatientMedicationProfileSearchProvider(IApplicationDbContext dbContext) : ISearchProvider
{
    public string Module => PharmacySearch.Module;

    public string Type => "patient";

    public string PermissionCode => "pharmacy:orders:read";

    public async Task<IReadOnlyList<SearchHitDto>> SearchAsync(string term, Guid? facilityId, int limit, CancellationToken cancellationToken)
    {
        var pattern = SearchScoring.Pattern(term);

        // Only patients pharmacy has an order for: the palette is not a patient index.
        var rows = await dbContext.Patients.AsNoTracking()
            .Where(p => EF.Functions.Like(p.Mrn.ToLower(), pattern, "\\")
                        || EF.Functions.Like(p.Name.LastName.ToLower(), pattern, "\\"))
            .Where(p => dbContext.PharmacyOrders.Any(o => o.PatientId == p.Id))
            .Take(limit * 3)
            .Select(p => new { p.Id, p.Mrn, p.Name.FirstName, p.Name.LastName })
            .ToListAsync(cancellationToken);

        return rows.Select(p => new SearchHitDto(
            Type, p.Id, $"{p.FirstName} {p.LastName}", p.Mrn,
            $"/pharmacy/patient-medications?patientId={p.Id}",
            SearchScoring.Score(term, p.Mrn, p.LastName))).ToList();
    }
}
