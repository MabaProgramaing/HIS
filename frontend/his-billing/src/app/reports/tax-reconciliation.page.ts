import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { AppShellLayoutComponent } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { TagModule } from 'primeng/tag';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { TaxReconciliation } from './tax-reconciliation.models';
import { TaxReconciliationService } from './tax-reconciliation.service';

@Component({
  selector: 'his-billing-tax-reconciliation-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, BillingNavComponent, DecimalPipe, ButtonModule, CardModule, TagModule, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="rec-page">
        <header class="rec-page__header">
          <div>
            <h1>{{ 'reports.taxReconciliation.title' | translate }}</h1>
            <p class="rec-page__subtitle">{{ 'reports.taxReconciliation.subtitle' | translate }}</p>
          </div>
          <p-button [label]="'common.refresh' | translate" severity="secondary" [loading]="loading()" (onClick)="load()" />
        </header>

        @if (loading()) {
          <p-card>
            <p class="rec-page__subtitle">{{ 'common.loading' | translate }}</p>
          </p-card>
        } @else if (reconciliation() === null || reconciliation()!.lines.length === 0) {
          <p-card>
            <div class="rec-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-percentage" aria-hidden="true"></i></span>
              <p class="billing-empty__title">{{ 'reports.taxReconciliation.emptyTitle' | translate }}</p>
              <p class="billing-empty__subtitle">{{ 'reports.taxReconciliation.emptySubtitle' | translate }}</p>
            </div>
          </p-card>
        } @else {
          <p-card>
            <table class="rec-page__table">
              <thead>
                <tr>
                  <th>{{ 'common.account' | translate }}</th>
                  <th class="rec-page__amount">{{ 'reports.shared.subledgerBalance' | translate }}</th>
                  <th class="rec-page__amount">{{ 'reports.shared.glBalance' | translate }}</th>
                  <th class="rec-page__amount">{{ 'reports.shared.difference' | translate }}</th>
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
                  <td>{{ 'common.total' | translate }}</td>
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
  styleUrl: './tax-reconciliation.page.scss',
})
export class TaxReconciliationPage {
  private readonly taxReconciliationService = inject(TaxReconciliationService);

  protected readonly reconciliation = signal<TaxReconciliation | null>(null);
  protected readonly loading = signal(false);

  constructor() {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.taxReconciliationService.get().subscribe({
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
