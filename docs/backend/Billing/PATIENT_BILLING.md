# Patient billing — linking visits and appointments to the billing module (2026-10-06)

## What it does

| Step | Where | What happens |
|---|---|---|
| Price list | EMR → Settings → Service Prices (`billing:services:manage`) | `BillableService` rows: code, bilingual name, category, price in the base currency (ILS). A **Consultation** service may name a department. |
| Charge capture | Opening a visit (`OpenEncounterCommandHandler`) | If the visit's department has an active consultation service, a `PatientCharge` is added **in the same save as the visit**. `SourceKey = visit-consultation:{encounterId}` has a unique index, so a retried request cannot charge twice. |
| Appointment link | Completing an appointment from New Visit | The visit's charges get the `AppointmentId`; the appointments board shows **Unbilled / Payment due / Paid** per appointment. |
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
- **Insurance / third-party payers:** not modelled. Every charge bills the patient's own account.
  Insurer billing (contracts, claims, co-pay splits) is a product decision still to be made.
- **Labs, imaging and procedures are not charged automatically yet.** Only the visit consultation
  fee is. Those orders can be charged by hand from the price list. Automatic capture from orders
  needs a mapping from each order definition to a service. That mapping is the next step, but it
  is not specified yet.

## Migration note

Adding `PatientBilling` took the Migrations folder past the 600,000-line compile budget, and main
had already crossed the 500,000 squash trigger. It was squashed as **link 7** into
`20261006075008_Baseline7`; see `docs/backend/Shared/migrations.md`. Verified on a database built
from main's chain: links 1–6 skip, link 7 creates the billing tables and collapses the history to
the single Baseline7 row, nothing is pending, and the schema matches a fresh Baseline7 database
apart from column order.
