using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Emr.Appointments;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Insurance;

/// <summary>The policy a split is computed under, with its plan's terms.</summary>
public sealed record InsuranceTerms(PatientInsurance Policy, PayerPlan Plan, InsurancePayer Payer)
{
    /// <summary>The plan pays nothing while the plan or its payer is switched off.</summary>
    public bool InForce => Plan.IsActive && Payer.IsActive;
}

/// <summary>
/// Splits a patient's charges between the patient and their insurer. For each charge, in the order it was
/// charged:
/// <list type="number">
/// <item>The payer's share is the plan's coverage % for the charge's category (0 for an uncovered
/// category, and 0 for one that needs prior approval while the charge has no approval number).</item>
/// <item>The plan's per-visit co-pay moves from the payer to the patient, once per visit across that
/// visit's charges (only as far as the payer's shares reach). A charge with no visit carries no co-pay.</item>
/// <item>The annual ceiling caps what the payer pays for the member per calendar year, counting what it
/// already accepted (insurer shares less rejections) on charges invoiced earlier.</item>
/// </list>
/// Charges outside the policy's validity dates, or with no active policy, are the patient's alone.
/// </summary>
public static class InsuranceSplitter
{
    /// <summary>The patient's active policy and its terms, or null for a self-pay patient.</summary>
    public static async Task<InsuranceTerms?> TermsForAsync(IApplicationDbContext dbContext, Guid patientId, CancellationToken cancellationToken)
    {
        var policy = await dbContext.PatientInsurances.AsNoTracking()
            .FirstOrDefaultAsync(p => p.PatientId == patientId && p.IsActive, cancellationToken);

        if (policy is null)
            return null;

        var plan = await dbContext.PayerPlans.AsNoTracking().Include(p => p.Coverage)
            .FirstAsync(p => p.Id == policy.PlanId, cancellationToken);
        var payer = await dbContext.InsurancePayers.AsNoTracking().FirstAsync(p => p.Id == policy.PayerId, cancellationToken);

        return new InsuranceTerms(policy, plan, payer);
    }

    /// <summary>
    /// The split for each of <paramref name="charges"/> (all pending, all the patient's), keyed by charge id.
    /// A charge the plan pays nothing toward has no entry.
    /// </summary>
    public static async Task<IReadOnlyDictionary<Guid, InsuranceSplit>> SplitAsync(
        IApplicationDbContext dbContext, InsuranceTerms? terms, IReadOnlyCollection<PatientCharge> charges, CancellationToken cancellationToken)
    {
        var splits = new Dictionary<Guid, InsuranceSplit>();

        if (terms is null || !terms.InForce || charges.Count == 0)
            return splits;

        var policyId = terms.Policy.Id;
        var pendingIds = charges.Select(c => c.Id).ToList();

        // What earlier invoices under this policy already used: co-pay per visit, and the year's insurer total.
        var earlier = await dbContext.PatientCharges.AsNoTracking()
            .Where(c => c.PatientInsuranceId == policyId && c.Status == PatientChargeStatus.Invoiced && !pendingIds.Contains(c.Id))
            .Select(c => new { c.EncounterId, c.ChargedAt, c.CopayAmount, c.InsurerShare, c.ClaimRejectedAmount })
            .ToListAsync(cancellationToken);

        var copayUsed = earlier.Where(c => c.EncounterId.HasValue)
            .GroupBy(c => c.EncounterId!.Value)
            .ToDictionary(g => g.Key, g => g.Sum(c => c.CopayAmount));

        var paidPerYear = earlier
            .GroupBy(c => ClinicClock.LocalDate(c.ChargedAt).Year)
            .ToDictionary(g => g.Key, g => g.Sum(c => c.InsurerShare - c.ClaimRejectedAmount));

        foreach (var charge in charges.OrderBy(c => c.ChargedAt).ThenBy(c => c.Id))
        {
            var date = ClinicClock.LocalDate(charge.ChargedAt);

            if (!terms.Policy.CoversDate(date))
                continue;

            var coverage = terms.Plan.CoverageFor(charge.Category);

            if (coverage is null || coverage.CoveragePercent <= 0 || (coverage.RequiresApproval && charge.ApprovalNumber is null))
                continue;

            var insurer = decimal.Round(charge.Amount * coverage.CoveragePercent / 100m, 2, MidpointRounding.AwayFromZero);
            var copay = 0m;

            if (charge.EncounterId is { } visit && terms.Plan.VisitCopay > 0)
            {
                var owed = Math.Max(0, terms.Plan.VisitCopay - copayUsed.GetValueOrDefault(visit));
                copay = Math.Min(owed, insurer);
                insurer -= copay;
                copayUsed[visit] = copayUsed.GetValueOrDefault(visit) + copay;
            }

            if (terms.Plan.AnnualCap is { } cap)
            {
                var used = paidPerYear.GetValueOrDefault(date.Year);
                insurer = Math.Max(0, Math.Min(insurer, cap - used));
                paidPerYear[date.Year] = used + insurer;
            }

            if (insurer > 0 || copay > 0)
                splits[charge.Id] = new InsuranceSplit(policyId, terms.Payer.Id, insurer, copay);
        }

        return splits;
    }

    /// <summary>Whether a pending charge is held at self-pay only because it lacks the payer's approval number.</summary>
    public static bool NeedsApproval(InsuranceTerms? terms, PatientCharge charge) =>
        terms is { InForce: true }
        && charge.Status == PatientChargeStatus.Pending
        && charge.ApprovalNumber is null
        && terms.Plan.CoverageFor(charge.Category) is { RequiresApproval: true, CoveragePercent: > 0 }
        && terms.Policy.CoversDate(ClinicClock.LocalDate(charge.ChargedAt));
}
