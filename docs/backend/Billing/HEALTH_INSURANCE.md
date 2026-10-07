# Health insurance — payers, plans, the patient/insurer split and monthly claims (2026-10-07)

Builds on [PATIENT_BILLING.md](PATIENT_BILLING.md). A patient's charges are split between the patient,
who is invoiced for their share at the desk, and the patient's insurer, whose shares are claimed
monthly as one invoice per payer.

## Model

| Entity (schema `billing`) | What it is |
|---|---|
| `InsurancePayer` | Who pays: kind `Government`, `Private`, `Unrwa` or `Charity` (NGO). Creating a payer opens its billing account (`Customer`, code `INS-{code}`, 30-day terms); claims are invoiced to it. |
| `PayerPlan` + `PayerPlanCoverage` | A payer's plan: coverage % (0–100) and *requires prior approval* per `BillableServiceCategory`, a fixed co-pay per visit, and an optional annual ceiling per member. A category without a row is not covered. (Named `PayerPlan`, not `InsurancePlan`, because HR already has an employee `InsurancePlan`.) |
| `PatientInsurance` | The patient's policy: plan, member number, valid from / to. At most one active policy per patient (filtered unique index); enrolling again ends the old one. |
| `PatientCharge` (new columns) | The split, frozen when the charge is invoiced: `PatientInsuranceId`, `InsurancePayerId`, `InsurerShare` (`PatientShare` = amount − insurer share), `CopayAmount`, `ApprovalNumber`, and the claim side: `ClaimBatchId`, `ClaimRejectedAmount`, coded `ClaimRejectionReasonItemId` + text snapshot. |
| `InsuranceClaimBatch` | One payer's claim for a period: `Draft` → `Submitted` (invoiced to the payer) → `Settled` (payer's answer recorded). Lines are the charges that carry its id. |

## The split (`InsuranceSplitter`)

Computed for pending charges in the order they were charged, under the patient's active policy:

1. **Coverage**: insurer share = amount × the plan's % for the charge's category (rounded to 0.01).
   0 when the category is not covered, when it requires approval and the charge has no approval
   number, when the charge's date is outside the policy's validity, or while the plan or payer is
   deactivated.
2. **Co-pay**: the plan's per-visit co-pay moves from the insurer to the patient, once per visit,
   across that visit's charges and across invoices (already-applied co-pay is read back from invoiced
   charges). A charge with no visit carries none.
3. **Annual ceiling**: the insurer pays at most the ceiling per calendar year (clinic time zone),
   counting what it already accepted this year (insurer shares less rejections).

The chart shows the split *live* for pending charges and the frozen split for invoiced ones.

## Flow

| Step | Where | What happens |
|---|---|---|
| Payers and plans | EMR → Settings → **Insurance Payers** (`billing:insurance:manage`) | Payer + plans with the coverage grid. Plan edits apply to charges invoiced afterwards. |
| Enrol the patient | Chart → Billing → Health insurance card (`billing:patient-charges:write`) | Pick payer/plan, member number, validity. "Make self-pay" ends the policy. |
| Approval number | Chart → Billing, ✓ button on a charge marked *Needs approval* | `PUT billing/insurance/charges/{id}/approval`; pending charges only. |
| Invoice | Chart → Billing → "Invoice selected" | The patient invoice carries only patient shares (an insured line reads "… - patient share", qty 1). A charge fully covered goes on no invoice (`SalesInvoiceId` null). If every selected charge is fully covered, no invoice is raised and the result says so. |
| Claim | EMR → **Insurance Claims** (`billing:insurance-claims:manage`) | "Insurer shares waiting to be claimed" per payer → *Create claim* for a period (number `CLM-{payer}-{yyyyMM}[-n]`). Lines can be taken out of a draft; a draft can be discarded. |
| Submit | Claims page | One sales invoice to the payer's account, one line per charge (`date | MRN | service | approval`), revenue account from the service, then posted when the user may post (same maker-checker as patient invoices). |
| Payer response | Claims page → "Record payer response" | Per line: rejected amount (≤ insurer share) + coded reason (`reason-claim-rejection` catalog). The rejected total is credited back on the payer's invoice (`IssueCustomerCreditNoteCommand`), so the invoice balance is what the payer accepted. Batch → `Settled`. |
| Payer payment | Claims page → "Record payer payment" | `RecordCustomerPaymentCommand` against the claim invoice to a cash/bank account; partial payments allowed. The claim shows *Paid* once the invoice is settled. |

### Reversals

- Cancelling/voiding a **patient** invoice returns its charges to `Pending` and clears their split
  (they are re-split on re-invoicing) — but is **refused** while any of those charges' insurer share
  is in a claim batch; take it out of the claim first.
- Cancelling/voiding a **claim** invoice reopens the batch as `Draft` (it can be corrected and
  resubmitted). A `Settled` batch has a credit note on its invoice and is not reopened.

## Decisions taken

- **Rejected amounts are written off** against the payer (credit note), not re-billed to the patient.
  Billing a rejection to the patient is a deliberate desk action (a manual charge) until the hospital
  asks for an automatic transfer.
- **The split is frozen at invoicing**, not at capture: approval numbers usually arrive after the
  order, and co-pay/ceiling depend on what was already invoiced.
- **One active policy per patient.** Secondary insurance (coordination of benefits) is not modelled.
- **Member and approval numbers are external identifiers** (free text by nature, like an MRN); all
  categorisation — payer kind, service category, rejection reason — is coded, per the structured-data
  policy.

## Go-live checklist

1. Everything in PATIENT_BILLING.md's checklist (fiscal period, `SalesInvoicePosted` rule, cash accounts).
2. A **bank/cash account** for payer remittances (marked as a cash account).
3. Payers and their plans in Settings → Insurance Payers.
4. Permissions: `billing:insurance:manage` for the billing supervisor; `billing:insurance-claims:manage`
   plus `billing:sales-invoices:post` and `billing:customer-payments:write` for the claims officer;
   the front desk keeps `billing:patient-charges:write`.

## API

`api/v1/billing/insurance/…`: `payers` (GET, POST), `payers/{id}` (PUT), `payers/{id}/active`,
`plans` (POST), `plans/{id}` (PUT), `plans/{id}/active`, `patients/{id}/policy` (PUT, DELETE),
`charges/{id}/approval` (PUT), `claims/unclaimed`, `claims` (GET, POST), `claims/{id}` (GET, DELETE),
`claims/{id}/lines/{chargeId}` (DELETE), `claims/{id}/submit`, `claims/{id}/settle`,
`claims/{id}/payments`. `GET billing/patients/{id}` now also returns `insurance`,
`pendingInsurerAmount` and the per-charge split and claim status.

## Migration

`20261007085219_HealthInsurance` — additive: five new tables and nine nullable/zero-default columns on
`billing.PatientCharges`. Existing charges are self-pay (insurer share 0). The rejection-reason catalog
is seeded additively by `ClinicalReferenceSeeder`; the two permissions by `IdentitySeeder`.
