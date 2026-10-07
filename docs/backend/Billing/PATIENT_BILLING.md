# Patient billing — linking visits and appointments to the billing module (2026-10-06)

## What it does

| Step | Where | What happens |
|---|---|---|
| Price list | EMR → Settings → Service Prices (`billing:services:manage`) | `BillableService` rows: code, bilingual name, category, price in the base currency (ILS). A **Consultation** service may name a department. |
| Charge capture | Opening a visit (`OpenEncounterCommandHandler`) | If the visit's department has an active consultation service, a `PatientCharge` is added **in the same save as the visit**. `SourceKey = visit-consultation:{encounterId}` has a unique index, so a retried request cannot charge twice. |
| Appointment link | Completing an appointment from New Visit | The visit's charges get the `AppointmentId`; the appointments board shows **Unbilled / Payment due / Paid** per appointment. |
| Order charges | Placing a lab, imaging or procedure order (`PlaceClinicalOrderCommandHandler`) | The service priced for that test, study or procedure is charged in the same save; cancelling the order voids it if not yet invoiced. |
| Manual charges | Chart → Billing tab (`billing:patient-charges:write`) | Any active service, optionally against a visit. Voiding needs a coded reason (`reason-charge-void` catalog). |
| Invoice | Chart → Billing → "Invoice selected" | Opens the patient's billing account on first use (`Customer.PatientId`, code `PT-{MRN}`), then sends the ordinary `CreateSalesInvoiceCommand` and `PostSalesInvoiceCommand`. Accounts come from the `SalesInvoicePosted` posting rule, numbering from the SalesInvoice sequence (created on first use for the fiscal year), the period from the open fiscal period containing today. Charges become `Invoiced`. |
| Payment | Chart → Billing → "Take payment" | `RecordCustomerPaymentCommand` against the invoice, to a cash account (`Account.IsCashAccount`). Partial payments are allowed; overpayment is refused. |
| Cancel / void invoice | Billing module | `VisitCharges.HandBackAsync` returns the invoice's charges to `Pending`, so they can be re-invoiced. |

Posting runs under its own permission (`billing:sales-invoices:post`), as billing's maker-checker
requires. A desk that may draft but not post leaves a **draft**, which someone with the posting
grant posts later. The nested commands run through the normal MediatR pipeline, so every
billing permission and data-scope rule still applies.

## Go-live checklist (production)

1. **Fiscal year and period** open for today: Billing → Fiscal years. Without it the Billing tab
   says so, and invoicing refuses with `PatientBilling.NoOpenFiscalPeriod`.
2. **Posting rule `SalesInvoicePosted`**, with receivable and revenue accounts: Billing → Posting
   rules.
3. **Cash account(s)** marked as cash accounts in the chart of accounts, for the desk tills.
4. **Service prices**: at least one consultation fee per department that should charge on visits.
5. **Permissions** for the front desk role: `billing:patient-charges:read/write`,
   `billing:sales-invoices:write` and `:post`, and `billing:customer-payments:write`.

## Decisions taken (and open)

- **When the consultation fee is charged:** when the visit opens, not at booking or check-in. A
  no-show is never charged, and a walk-in is charged the same way.
- **Currency:** prices and patient invoices are in the base currency. Multi-currency pricing is
  left for when a priced service needs it.
- **Insurance / third-party payers (2026-10-07):** modelled — see
  [HEALTH_INSURANCE.md](HEALTH_INSURANCE.md). An insured patient's charges are split at invoicing:
  the patient invoice carries the patient share; the insurer share is claimed monthly per payer.
- **Labs, imaging and procedures (2026-10-06):** a Laboratory, Imaging or Procedure service can
  name one lab test, imaging study or procedure definition, with one active service per
  definition. Placing an order for it charges that price in the order's own save
  (`SourceKey = order:{orderId}`, with the visit and the visit's appointment). Cancelling the order
  voids a pending charge with the coded reason "Service not performed". A charge already on an
  invoice is left for billing to credit; the clinical side never rewrites an invoice. Discontinued
  orders keep their charge, since the work was at least started.

## Migration note

`20261006081321_PatientBilling` is an ordinary, additive migration after main's
`20261006074411_Baseline7` (link 7, PR #131): it adds `billing.BillableServices`,
`billing.PatientCharges` and `billing.Customers.PatientId`. Production applies it at boot through
`Database.Migrate()`. With it, the Migrations folder is about 222,000 lines, well under the
500,000-line squash trigger.
