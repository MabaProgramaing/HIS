using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Emr.Patients.DTOs;
using GreenLand.Domain.Entities.Emr;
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

    /// <summary>
    /// What a palette hit says instead of a confidential patient's identifiers (HIS-149, HIS-176).
    ///
    /// <para>
    /// Shared by both palette paths that can reach a patient, because they are the same promise made
    /// twice: <b>HIS-176 exists precisely because one of them made it and the other did not</b>, and two
    /// copies of the sentence would be the next way for them to disagree.
    /// </para>
    /// </summary>
    internal const string RedactedPatient = "[Restricted patient -- requires emr:patients:restricted:read]";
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

/// <summary>
/// The FOURTH patient read path (HIS-176), and the one a fix to the other three forgets: an order hit's
/// title and subtitle are built from the patient's name and MRN, under <c>pharmacy:orders:read</c>.
///
/// <para>
/// <b>Why this was worse than the gap it sat beside.</b> After HIS-149 the palette redacted a
/// confidential patient when the searcher typed their name, and handed over the same patient's name and
/// MRN when the searcher typed their medication — same palette, same session, same permission. A user who
/// sees the redaction reasonably concludes the palette respects confidentiality, so <b>a partial fix that
/// looks complete removes the reader's reason to doubt it.</b>
/// </para>
///
/// <para>
/// <b>The treatment matches <see cref="PatientMedicationProfileSearchProvider"/>, not the search screen</b>
/// — and the two shipped treatments genuinely differ. <c>SearchPatientsQueryHandler</c> keeps the name the
/// searcher typed and drops the other identifiers; the palette replaces the title outright. The palette is
/// the right sibling here: it fires on keystrokes across every module at once, so a hit's title is read by
/// somebody who did not necessarily type a patient's name at all.
/// </para>
///
/// <para>
/// <b>One deliberate deviation, stated rather than smuggled: the medication survives the redaction.</b> A
/// redacted order hit whose title were only the placeholder would be indistinguishable from every other
/// redacted order and useless as a search result. The medication text is not a patient identifier — it
/// says a restricted patient somewhere has an order for paracetamol, which is what the searcher typed —
/// and the row keeps its deep link, so a caller who should have access can still get there and be audited
/// by the gated read at the other end.
/// </para>
/// </summary>
public sealed class PharmacyOrderSearchProvider(IApplicationDbContext dbContext, ICurrentUserService currentUser) : ISearchProvider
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
                    .Select(p => new { p.Mrn, p.Name.FirstName, p.Name.LastName, p.ConfidentialityLevel })
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var mayReadConfidential = currentUser.HasPermission(PatientDto.RestrictedPermissionCode);

        return rows.Select(o =>
        {
            // Redacted rather than filtered out, and scored the same way either side of the branch: a hit
            // that disappeared would disclose the patient's confidentiality by its absence to anybody who
            // knew the order existed, and a hit that ranked differently would do the same by its position.
            //
            // No audit event, matching the other palette path: this fires on typing, and a row per
            // keystroke would bury the chart opens that matter. The disclosure worth recording happens
            // when the order behind this link is opened, where it is already audited.
            var confidential = o.Patient is not null
                && o.Patient.ConfidentialityLevel != PatientConfidentialityLevel.Normal;

            var score = SearchScoring.Score(term, o.Patient?.Mrn, o.MedicationDisplay);

            return confidential && !mayReadConfidential
                ? new SearchHitDto(
                    Type, o.Id, $"{PharmacySearch.RedactedPatient} — {o.MedicationDisplay}",
                    $"{o.Priority} · {o.Status}",
                    $"/pharmacy/queue/{o.Id}", score)
                : new SearchHitDto(
                    Type, o.Id, $"{o.Patient?.FirstName} {o.Patient?.LastName} — {o.MedicationDisplay}".Trim(),
                    $"{o.Patient?.Mrn} · {o.Priority} · {o.Status}",
                    $"/pharmacy/queue/{o.Id}", score);
        }).ToList();
    }
}

/// <summary>
/// The third patient read path, and the one a partial fix forgets (HIS-149): it is reached under
/// <c>pharmacy:orders:read</c>, not an EMR permission at all, so a confidentiality check written only
/// into the EMR feature folder would never have covered it.
///
/// <para>
/// <b>And it is the one a partial fix forgot AGAIN, on a different axis (HIS-219).</b> The feature's own
/// class comment promises the palette is <i>"facility-scoped … so a restricted storekeeper's palette is as
/// narrow as their lists"</i>, and <see cref="PharmacyOrderSearchProvider"/> seventy lines above honours
/// that. This provider did not: it kept any patient for whom <b>any</b> pharmacy order existed, anywhere.
/// So a pharmacist without <c>pharmacy:orders:cross-facility:read</c> got a palette whose ORDERS were
/// correctly narrowed and whose PATIENTS were not — three letters returned the names and MRNs of patients
/// whose only pharmacy order was at another facility.
/// </para>
///
/// <para>
/// <b>Confidentiality was never the missing control here, and that is the point.</b> HIS-176's redaction
/// worked throughout: a restricted patient came back as a placeholder. But confidentiality level and
/// facility are <b>different axes</b>, and an ordinary patient at another facility was disclosed in full.
/// </para>
/// </summary>
public sealed class PatientMedicationProfileSearchProvider(IApplicationDbContext dbContext, ICurrentUserService currentUser) : ISearchProvider
{
    public string Module => PharmacySearch.Module;

    public string Type => "patient";

    public string PermissionCode => "pharmacy:orders:read";

    public async Task<IReadOnlyList<SearchHitDto>> SearchAsync(string term, Guid? facilityId, int limit, CancellationToken cancellationToken)
    {
        var pattern = SearchScoring.Pattern(term);

        // The set of orders that count as "pharmacy has seen this patient", narrowed to the caller's
        // facility when they have one (HIS-219). Composed once and used inside the existence check below,
        // rather than written twice, so the scoped and unscoped paths cannot drift apart.
        //
        // The expression is PharmacyOrderSearchProvider's, deliberately -- warehouse to facility, and an
        // order with a NULL PharmacyLocationId kept. A verified order that has not been routed to a
        // location yet belongs to no facility, and dropping those would hide unrouted work from everybody
        // rather than narrow anything. Two providers answering the same question differently is how the
        // palette came to disagree with itself in the first place.
        var orders = dbContext.PharmacyOrders.AsNoTracking();

        if (facilityId is { } id)
        {
            var locationIds = dbContext.PharmacyLocations
                .Where(l => dbContext.Warehouses.Any(w => w.Id == l.WarehouseId && w.FacilityId == id))
                .Select(l => (Guid?)l.Id);
            orders = orders.Where(o => o.PharmacyLocationId == null || locationIds.Contains(o.PharmacyLocationId));
        }

        // Only patients pharmacy has an order for: the palette is not a patient index.
        var rows = await dbContext.Patients.AsNoTracking()
            .Where(p => EF.Functions.Like(p.Mrn.ToLower(), pattern, "\\")
                        || EF.Functions.Like(p.Name.LastName.ToLower(), pattern, "\\"))
            .Where(p => orders.Any(o => o.PatientId == p.Id))
            .Take(limit * 3)
            .Select(p => new { p.Id, p.Mrn, p.Name.FirstName, p.Name.LastName, p.ConfidentialityLevel })
            .ToListAsync(cancellationToken);

        var mayReadConfidential = currentUser.HasPermission(PatientDto.RestrictedPermissionCode);

        return rows.Select(p =>
        {
            // Redacted rather than filtered out, for the same reason as the search screen: a hit that
            // silently disappears sends the searcher somewhere with fewer controls on it. The row keeps
            // its id and its deep link, so a caller who should have access knows what to ask for.
            //
            // No audit event here, unlike SearchPatientsQueryHandler. The palette fires on typing, and an
            // audit row per keystroke would bury the chart opens that matter inside the noise -- the
            // disclosure worth recording happens when the profile behind this link is opened.
            var confidential = p.ConfidentialityLevel != PatientConfidentialityLevel.Normal;

            return confidential && !mayReadConfidential
                ? new SearchHitDto(Type, p.Id, PharmacySearch.RedactedPatient, null,
                    $"/pharmacy/patients/{p.Id}/profile",
                    SearchScoring.Score(term, p.Mrn, p.LastName))
                : new SearchHitDto(Type, p.Id, $"{p.FirstName} {p.LastName}", p.Mrn,
                    $"/pharmacy/patients/{p.Id}/profile",
                    SearchScoring.Score(term, p.Mrn, p.LastName));
        }).ToList();
    }
}
