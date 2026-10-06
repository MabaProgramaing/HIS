import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AppShellLayoutComponent } from '@greenland/his-shared';
import { CardModule } from 'primeng/card';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { TranslatePipe } from '@ngx-translate/core';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { JournalEntryDetail } from '../journal-entries/journal-entry.models';
import { JournalEntryService } from '../journal-entries/journal-entry.service';
import { AccountActivity } from './account-activity.models';
import { AccountActivityService } from './account-activity.service';

/** A human label (a translation key) and, where the app has a screen for it, a route for a Journal Entry's own SourceType
 * (spec §87) -- the last step of account -> journal -> source document (spec §75 drill-down). */
const SOURCE_LABELS: Record<string, { label: string; route: string }> = {
  SalesInvoice: { label: 'accountActivity.sources.SalesInvoice', route: '/sales-invoices' },
  PurchaseInvoice: { label: 'accountActivity.sources.PurchaseInvoice', route: '/purchase-invoices' },
  CustomerPayment: { label: 'accountActivity.sources.CustomerPayment', route: '/customer-payments' },
  SupplierPayment: { label: 'accountActivity.sources.SupplierPayment', route: '/supplier-payments' },
  CustomerAdvance: { label: 'accountActivity.sources.CustomerAdvance', route: '/customer-payments' },
  SupplierAdvance: { label: 'accountActivity.sources.SupplierAdvance', route: '/supplier-payments' },
  CustomerRefund: { label: 'accountActivity.sources.CustomerRefund', route: '/customer-payments' },
  CustomerCreditNote: { label: 'accountActivity.sources.CustomerCreditNote', route: '/sales-invoices' },
  SupplierCreditApplication: { label: 'accountActivity.sources.SupplierCreditApplication', route: '/supplier-payments' },
  CustomerCreditApplication: { label: 'accountActivity.sources.CustomerCreditApplication', route: '/customer-payments' },
  SalesReturn: { label: 'accountActivity.sources.SalesReturn', route: '/delivery-notes' },
  BankDeposit: { label: 'accountActivity.sources.BankDeposit', route: '/bank-accounts' },
  BankWithdrawal: { label: 'accountActivity.sources.BankWithdrawal', route: '/bank-accounts' },
  BankTransfer: { label: 'accountActivity.sources.BankTransfer', route: '/bank-accounts' },
  IncomingCheque: { label: 'accountActivity.sources.IncomingCheque', route: '/cheques' },
  OutgoingCheque: { label: 'accountActivity.sources.OutgoingCheque', route: '/cheques' },
  PettyCashFunding: { label: 'accountActivity.sources.PettyCashFunding', route: '/petty-cash' },
  PettyCashReplenishment: { label: 'accountActivity.sources.PettyCashReplenishment', route: '/petty-cash' },
  PettyCashSettlement: { label: 'accountActivity.sources.PettyCashSettlement', route: '/petty-cash' },
  Depreciation: { label: 'accountActivity.sources.Depreciation', route: '/fixed-assets' },
  AssetImpairment: { label: 'accountActivity.sources.AssetImpairment', route: '/fixed-assets' },
  AssetRevaluation: { label: 'accountActivity.sources.AssetRevaluation', route: '/fixed-assets' },
  FixedAssetDisposal: { label: 'accountActivity.sources.FixedAssetDisposal', route: '/fixed-assets' },
  FixedAssetSale: { label: 'accountActivity.sources.FixedAssetSale', route: '/fixed-assets' },
  Accrual: { label: 'accountActivity.sources.Accrual', route: '/accruals' },
  PrepaidSchedule: { label: 'accountActivity.sources.PrepaidSchedule', route: '/prepaid-schedules' },
  LandedCostAllocation: { label: 'accountActivity.sources.LandedCostAllocation', route: '/landed-costs' },
  CurrencyRevaluation: { label: 'accountActivity.sources.CurrencyRevaluation', route: '/currency-revaluation' },
  IntercompanyTransaction: { label: 'accountActivity.sources.IntercompanyTransaction', route: '/intercompany' },
  RecurringJournal: { label: 'accountActivity.sources.RecurringJournal', route: '/recurring-journals' },
  FiscalYearClosing: { label: 'accountActivity.sources.FiscalYearClosing', route: '/fiscal-years' },
};

@Component({
  selector: 'his-billing-account-activity-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, BillingNavComponent, DecimalPipe, RouterLink, CardModule, TableModule, TagModule, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="aa-page">
        <header class="aa-page__header">
          <div>
            <h1>{{ 'accountActivity.title' | translate }}</h1>
            @if (activity(); as a) {
              <p class="aa-page__subtitle">
                {{ 'accountActivity.subtitle' | translate: { code: a.accountCode, name: a.accountName, from: a.from, to: a.to } }}
              </p>
            }
          </div>
        </header>

        @if (loading()) {
          <p-card><p class="aa-page__subtitle">{{ 'common.loading' | translate }}</p></p-card>
        } @else if (activity(); as a) {
          <p-card>
            <p-table [value]="a.lines" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.date' | translate }}</th>
                  <th>{{ 'accountActivity.journalEntry' | translate }}</th>
                  <th>{{ 'common.description' | translate }}</th>
                  <th>{{ 'accountActivity.source' | translate }}</th>
                  <th class="aa-page__num">{{ 'common.debit' | translate }}</th>
                  <th class="aa-page__num">{{ 'common.credit' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-line>
                <tr>
                  <td>{{ line.entryDate }}</td>
                  <td>
                    <button type="button" class="aa-page__entry-link" (click)="toggle(line.journalEntryId)">{{ line.journalEntryNumber }}</button>
                    <p-tag [severity]="line.status === 'Reversed' ? 'warn' : 'success'" [value]="('accountActivity.status.' + line.status) | translate" />
                  </td>
                  <td>{{ line.description }}</td>
                  <td>
                    @if (sourceLabel(line.sourceType); as source) {
                      @if (source.route) {
                        <a [routerLink]="source.route">{{ source.label | translate }}</a>
                      } @else {
                        {{ source.label | translate }}
                      }
                    } @else {
                      <span class="aa-page__hand-keyed">{{ 'accountActivity.handKeyed' | translate }}</span>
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
                              <th>{{ 'common.account' | translate }}</th>
                              <th>{{ 'common.description' | translate }}</th>
                              <th class="aa-page__num">{{ 'common.debit' | translate }}</th>
                              <th class="aa-page__num">{{ 'common.credit' | translate }}</th>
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
                        <p class="aa-page__subtitle">{{ 'accountActivity.loadingEntry' | translate }}</p>
                      }
                    </td>
                  </tr>
                }
              </ng-template>
              <ng-template #footer>
                <tr class="aa-page__totals-row">
                  <td colspan="4">{{ 'common.total' | translate }}</td>
                  <td class="aa-page__num">{{ a.totalDebit | number: '1.2-2' }}</td>
                  <td class="aa-page__num">{{ a.totalCredit | number: '1.2-2' }}</td>
                </tr>
              </ng-template>
            </p-table>
          </p-card>
        } @else {
          <p-card><p class="aa-page__subtitle">{{ 'accountActivity.empty' | translate }}</p></p-card>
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
