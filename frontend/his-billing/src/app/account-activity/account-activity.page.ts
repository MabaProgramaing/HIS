import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AppShellLayoutComponent } from '@greenland/his-shared';
import { CardModule } from 'primeng/card';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { JournalEntryDetail } from '../journal-entries/journal-entry.models';
import { JournalEntryService } from '../journal-entries/journal-entry.service';
import { AccountActivity } from './account-activity.models';
import { AccountActivityService } from './account-activity.service';

/** A human label and, where the app has a screen for it, a route for a Journal Entry's own SourceType
 * (spec §87) -- the last step of account -> journal -> source document (spec §75 drill-down). */
const SOURCE_LABELS: Record<string, { label: string; route: string }> = {
  SalesInvoice: { label: 'Sales Invoice', route: '/sales-invoices' },
  PurchaseInvoice: { label: 'Purchase Invoice', route: '/purchase-invoices' },
  CustomerPayment: { label: 'Customer Payment', route: '/customer-payments' },
  SupplierPayment: { label: 'Supplier Payment', route: '/supplier-payments' },
  CustomerAdvance: { label: 'Customer Advance', route: '/customer-payments' },
  SupplierAdvance: { label: 'Supplier Advance', route: '/supplier-payments' },
  CustomerRefund: { label: 'Customer Refund', route: '/customer-payments' },
  CustomerCreditNote: { label: 'Customer Credit Note', route: '/sales-invoices' },
  SupplierCreditApplication: { label: 'Supplier Credit Application', route: '/supplier-payments' },
  CustomerCreditApplication: { label: 'Customer Credit Application', route: '/customer-payments' },
  SalesReturn: { label: 'Sales Return', route: '/delivery-notes' },
  BankDeposit: { label: 'Bank Deposit', route: '/bank-accounts' },
  BankWithdrawal: { label: 'Bank Withdrawal', route: '/bank-accounts' },
  BankTransfer: { label: 'Bank Transfer', route: '/bank-accounts' },
  IncomingCheque: { label: 'Incoming Cheque', route: '/cheques' },
  OutgoingCheque: { label: 'Outgoing Cheque', route: '/cheques' },
  PettyCashFunding: { label: 'Petty Cash Funding', route: '/petty-cash' },
  PettyCashReplenishment: { label: 'Petty Cash Replenishment', route: '/petty-cash' },
  PettyCashSettlement: { label: 'Petty Cash Settlement', route: '/petty-cash' },
  Depreciation: { label: 'Depreciation', route: '/fixed-assets' },
  AssetImpairment: { label: 'Asset Impairment', route: '/fixed-assets' },
  AssetRevaluation: { label: 'Asset Revaluation', route: '/fixed-assets' },
  FixedAssetDisposal: { label: 'Fixed Asset Disposal', route: '/fixed-assets' },
  FixedAssetSale: { label: 'Fixed Asset Sale', route: '/fixed-assets' },
  Accrual: { label: 'Accrual', route: '/accruals' },
  PrepaidSchedule: { label: 'Prepaid Schedule', route: '/prepaid-schedules' },
  LandedCostAllocation: { label: 'Landed Cost Allocation', route: '/landed-costs' },
  CurrencyRevaluation: { label: 'Currency Revaluation', route: '/currency-revaluation' },
  IntercompanyTransaction: { label: 'Intercompany Transaction', route: '/intercompany' },
  RecurringJournal: { label: 'Recurring Journal', route: '/recurring-journals' },
  FiscalYearClosing: { label: 'Fiscal Year Closing', route: '/fiscal-years' },
};

@Component({
  selector: 'his-billing-account-activity-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, BillingNavComponent, DecimalPipe, RouterLink, CardModule, TableModule, TagModule],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="aa-page">
        <header class="aa-page__header">
          <div>
            <h1>Account Activity</h1>
            @if (activity(); as a) {
              <p class="aa-page__subtitle">
                {{ a.accountCode }} — {{ a.accountName }}, {{ a.from }} to {{ a.to }} (spec &sect;75 drill-down: account
                &rarr; journal entry &rarr; source document).
              </p>
            }
          </div>
        </header>

        @if (loading()) {
          <p-card><p class="aa-page__subtitle">Loading…</p></p-card>
        } @else if (activity(); as a) {
          <p-card>
            <p-table [value]="a.lines" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>Date</th>
                  <th>Journal Entry</th>
                  <th>Description</th>
                  <th>Source</th>
                  <th class="aa-page__num">Debit</th>
                  <th class="aa-page__num">Credit</th>
                </tr>
              </ng-template>
              <ng-template #body let-line>
                <tr>
                  <td>{{ line.entryDate }}</td>
                  <td>
                    <button type="button" class="aa-page__entry-link" (click)="toggle(line.journalEntryId)">{{ line.journalEntryNumber }}</button>
                    <p-tag [severity]="line.status === 'Reversed' ? 'warn' : 'success'" [value]="line.status" />
                  </td>
                  <td>{{ line.description }}</td>
                  <td>
                    @if (sourceLabel(line.sourceType); as source) {
                      @if (source.route) {
                        <a [routerLink]="source.route">{{ source.label }}</a>
                      } @else {
                        {{ source.label }}
                      }
                    } @else {
                      <span class="aa-page__hand-keyed">Hand-keyed journal entry</span>
                    }
                  </td>
                  <td class="aa-page__num">{{ line.debit | number: '1.2-2' }}</td>
                  <td class="aa-page__num">{{ line.credit | number: '1.2-2' }}</td>
                </tr>
                @if (expanded().has(line.journalEntryId)) {
                  <tr class="aa-page__detail-row">
                    <td colspan="6">
                      @if (details().get(line.journalEntryId); as detail) {
                        <table class="aa-page__lines">
                          <thead>
                            <tr>
                              <th>Account</th>
                              <th>Description</th>
                              <th class="aa-page__num">Debit</th>
                              <th class="aa-page__num">Credit</th>
                            </tr>
                          </thead>
                          <tbody>
                            @for (l of detail.lines; track l.id) {
                              <tr>
                                <td>{{ l.accountCode }} — {{ l.accountName }}</td>
                                <td>{{ l.description }}</td>
                                <td class="aa-page__num">{{ l.debitAmount | number: '1.2-2' }}</td>
                                <td class="aa-page__num">{{ l.creditAmount | number: '1.2-2' }}</td>
                              </tr>
                            }
                          </tbody>
                        </table>
                      } @else {
                        <p class="aa-page__subtitle">Loading entry…</p>
                      }
                    </td>
                  </tr>
                }
              </ng-template>
              <ng-template #footer>
                <tr class="aa-page__totals-row">
                  <td colspan="4">Total</td>
                  <td class="aa-page__num">{{ a.totalDebit | number: '1.2-2' }}</td>
                  <td class="aa-page__num">{{ a.totalCredit | number: '1.2-2' }}</td>
                </tr>
              </ng-template>
            </p-table>
          </p-card>
        } @else {
          <p-card><p class="aa-page__subtitle">No account, date range or activity to show.</p></p-card>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './account-activity.page.scss',
})
export class AccountActivityPage {
  private readonly route = inject(ActivatedRoute);
  private readonly accountActivityService = inject(AccountActivityService);
  private readonly journalEntryService = inject(JournalEntryService);

  protected readonly loading = signal(true);
  protected readonly activity = signal<AccountActivity | null>(null);
  protected readonly expanded = signal<ReadonlySet<string>>(new Set());
  protected readonly details = signal<ReadonlyMap<string, JournalEntryDetail>>(new Map());

  constructor() {
    this.route.queryParamMap.pipe(takeUntilDestroyed()).subscribe((params) => {
      const accountId = params.get('accountId');
      const from = params.get('from');
      const to = params.get('to');

      if (!accountId || !from || !to) {
        this.activity.set(null);
        this.loading.set(false);
        return;
      }

      this.loading.set(true);
      this.accountActivityService.get(accountId, from, to, params.get('companyId'), params.get('branchId')).subscribe({
        next: (a) => {
          this.activity.set(a);
          this.loading.set(false);
        },
        error: () => {
          this.activity.set(null);
          this.loading.set(false);
        },
      });
    });
  }

  protected sourceLabel(sourceType: string | null): { label: string; route: string | null } | null {
    if (!sourceType) {
      return null;
    }

    return SOURCE_LABELS[sourceType] ?? { label: sourceType, route: null };
  }

  protected toggle(journalEntryId: string): void {
    const next = new Set(this.expanded());

    if (next.has(journalEntryId)) {
      next.delete(journalEntryId);
      this.expanded.set(next);
      return;
    }

    next.add(journalEntryId);
    this.expanded.set(next);

    if (!this.details().has(journalEntryId)) {
      this.journalEntryService.getById(journalEntryId).subscribe((detail) => {
        const map = new Map(this.details());
        map.set(journalEntryId, detail);
        this.details.set(map);
      });
    }
  }
}
