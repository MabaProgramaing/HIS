import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { AppShellLayoutComponent } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { TagModule } from 'primeng/tag';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { ApReconciliation } from './ap-reconciliation.models';
import { ApReconciliationService } from './ap-reconciliation.service';

@Component({
  selector: 'his-billing-ap-reconciliation-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, BillingNavComponent, DecimalPipe, ButtonModule, CardModule, TagModule],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="rec-page">
        <header class="rec-page__header">
          <div>
            <h1>AP Reconciliation</h1>
            <p class="rec-page__subtitle">Spec §88 Subledger to GL Reconciliation: for each Accounts Payable account, compares the AP subledger's total (every outstanding Purchase Invoice balance, right now) against that account's own cumulative GL balance (every Posted/Reversed Journal Entry line ever posted to it, also right now). A non-zero Difference means something posted to the account outside the normal invoice/payment/debit-note commands.</p>
          </div>
          <p-button label="Refresh" severity="secondary" [loading]="loading()" (onClick)="load()" />
        </header>

        @if (loading()) {
          <p-card>
            <p class="rec-page__subtitle">Loading...</p>
          </p-card>
        } @else if (reconciliation() === null || reconciliation()!.lines.length === 0) {
          <p-card>
            <div class="rec-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-truck" aria-hidden="true"></i></span>
              <p class="billing-empty__title">No outstanding AP activity</p>
              <p class="billing-empty__subtitle">Nothing Posted or PartiallyPaid exists to reconcile yet.</p>
            </div>
          </p-card>
        } @else {
          <p-card>
            <table class="rec-page__table">
              <thead>
                <tr>
                  <th>Account</th>
                  <th class="rec-page__amount">Subledger Balance</th>
                  <th class="rec-page__amount">GL Balance</th>
                  <th class="rec-page__amount">Difference</th>
                </tr>
              </thead>
              <tbody>
                @for (line of reconciliation()!.lines; track line.accountId) {
                  <tr>
                    <td>{{ line.accountCode }} -- {{ line.accountName }}</td>
                    <td class="rec-page__amount">{{ line.subledgerBalance | number: '1.2-2' }}</td>
                    <td class="rec-page__amount">{{ line.glBalance | number: '1.2-2' }}</td>
                    <td class="rec-page__amount">
                      <p-tag [severity]="line.difference === 0 ? 'success' : 'danger'" [value]="(line.difference | number: '1.2-2') ?? ''" />
                    </td>
                  </tr>
                }
                <tr class="rec-page__totals-row">
                  <td>Total</td>
                  <td class="rec-page__amount">{{ reconciliation()!.totalSubledgerBalance | number: '1.2-2' }}</td>
                  <td class="rec-page__amount">{{ reconciliation()!.totalGlBalance | number: '1.2-2' }}</td>
                  <td class="rec-page__amount">
                    <p-tag [severity]="reconciliation()!.totalDifference === 0 ? 'success' : 'danger'" [value]="(reconciliation()!.totalDifference | number: '1.2-2') ?? ''" />
                  </td>
                </tr>
              </tbody>
            </table>
          </p-card>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './ap-reconciliation.page.scss',
})
export class ApReconciliationPage {
  private readonly apReconciliationService = inject(ApReconciliationService);

  protected readonly reconciliation = signal<ApReconciliation | null>(null);
  protected readonly loading = signal(false);

  constructor() {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.apReconciliationService.get().subscribe({
      next: (reconciliation) => {
        this.reconciliation.set(reconciliation);
        this.loading.set(false);
      },
      error: () => {
        this.reconciliation.set(null);
        this.loading.set(false);
      },
    });
  }
}
