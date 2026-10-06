import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { RouterLink } from '@angular/router';
import { AppShellLayoutComponent } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { TagModule } from 'primeng/tag';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { ReconciliationCenter } from './reconciliation-center.models';
import { ReconciliationCenterService } from './reconciliation-center.service';

@Component({
  selector: 'his-billing-reconciliation-center-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, BillingNavComponent, RouterLink, DecimalPipe, ButtonModule, CardModule, TagModule, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="center-page">
        <header class="center-page__header">
          <div>
            <h1>{{ 'reports.reconciliationCenter.title' | translate }}</h1>
            <p class="center-page__subtitle">
              {{ 'reports.reconciliationCenter.subtitle' | translate }}
            </p>
          </div>
          <p-button [label]="'common.refresh' | translate" severity="secondary" [loading]="loading()" (onClick)="load()" />
        </header>

        @if (loading()) {
          <p-card>
            <p class="center-page__subtitle">{{ 'common.loading' | translate }}</p>
          </p-card>
        } @else if (center(); as data) {
          <div class="center-page__grid">
            <p-card [header]="'reports.reconciliationCenter.ar' | translate">
              <div class="center-page__summary">
                <p-tag [severity]="data.ar.totalDifference === 0 ? 'success' : 'danger'" [value]="(data.ar.totalDifference | number: '1.2-2') ?? ''" />
                <span class="center-page__summary-label">{{ 'reports.shared.difference' | translate }}</span>
              </div>
              <a routerLink="/ar-reconciliation" class="center-page__link">{{ 'reports.reconciliationCenter.viewDetails' | translate }} <i class="pi pi-arrow-right" aria-hidden="true"></i></a>
            </p-card>

            <p-card [header]="'reports.reconciliationCenter.ap' | translate">
              <div class="center-page__summary">
                <p-tag [severity]="data.ap.totalDifference === 0 ? 'success' : 'danger'" [value]="(data.ap.totalDifference | number: '1.2-2') ?? ''" />
                <span class="center-page__summary-label">{{ 'reports.shared.difference' | translate }}</span>
              </div>
              <a routerLink="/ap-reconciliation" class="center-page__link">{{ 'reports.reconciliationCenter.viewDetails' | translate }} <i class="pi pi-arrow-right" aria-hidden="true"></i></a>
            </p-card>

            <p-card [header]="'reports.reconciliationCenter.tax' | translate">
              <div class="center-page__summary">
                <p-tag [severity]="data.tax.totalDifference === 0 ? 'success' : 'danger'" [value]="(data.tax.totalDifference | number: '1.2-2') ?? ''" />
                <span class="center-page__summary-label">{{ 'reports.shared.difference' | translate }}</span>
              </div>
              <a routerLink="/tax-reconciliation" class="center-page__link">{{ 'reports.reconciliationCenter.viewDetails' | translate }} <i class="pi pi-arrow-right" aria-hidden="true"></i></a>
            </p-card>

            <p-card [header]="'reports.reconciliationCenter.bankUnreconciled' | translate">
              @if (data.bank; as bank) {
                <div class="center-page__summary">
                  <p-tag
                    [severity]="bank.totalUnmatchedTransactionCount === 0 ? 'success' : 'warn'"
                    [value]="(bank.totalUnmatchedAmount | number: '1.2-2') ?? ''"
                  />
                  <span class="center-page__summary-label">{{ 'reports.reconciliationCenter.unmatchedCount' | translate: { count: bank.totalUnmatchedTransactionCount } }}</span>
                </div>
              } @else {
                <p class="center-page__subtitle">{{ 'reports.reconciliationCenter.noBankAccess' | translate }}</p>
              }
            </p-card>
          </div>

          <p-card [header]="'reports.reconciliationCenter.fixedAssets' | translate">
            @if (data.fixedAsset.lines.length === 0) {
              <div class="center-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-building" aria-hidden="true"></i></span>
                <p class="billing-empty__title">{{ 'reports.reconciliationCenter.noFixedAssetActivity' | translate }}</p>
                <p class="billing-empty__subtitle">{{ 'reports.reconciliationCenter.nothingActive' | translate }}</p>
              </div>
            } @else {
              <table class="center-page__table">
                <thead>
                  <tr>
                    <th>{{ 'common.account' | translate }}</th>
                    <th class="center-page__amount">{{ 'reports.reconciliationCenter.registerBalance' | translate }}</th>
                    <th class="center-page__amount">{{ 'reports.shared.glBalance' | translate }}</th>
                    <th class="center-page__amount">{{ 'reports.shared.difference' | translate }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (line of data.fixedAsset.lines; track line.accountId) {
                    <tr>
                      <td>{{ line.accountCode }} -- {{ line.accountName }}</td>
                      <td class="center-page__amount">{{ line.subledgerBalance | number: '1.2-2' }}</td>
                      <td class="center-page__amount">{{ line.glBalance | number: '1.2-2' }}</td>
                      <td class="center-page__amount">
                        <p-tag [severity]="line.difference === 0 ? 'success' : 'danger'" [value]="(line.difference | number: '1.2-2') ?? ''" />
                      </td>
                    </tr>
                  }
                  <tr class="center-page__totals-row">
                    <td>{{ 'common.total' | translate }}</td>
                    <td class="center-page__amount">{{ data.fixedAsset.totalSubledgerBalance | number: '1.2-2' }}</td>
                    <td class="center-page__amount">{{ data.fixedAsset.totalGlBalance | number: '1.2-2' }}</td>
                    <td class="center-page__amount">
                      <p-tag [severity]="data.fixedAsset.totalDifference === 0 ? 'success' : 'danger'" [value]="(data.fixedAsset.totalDifference | number: '1.2-2') ?? ''" />
                    </td>
                  </tr>
                </tbody>
              </table>
            }
          </p-card>

          @if (data.bank; as bank) {
            <p-card [header]="'reports.reconciliationCenter.bankByAccount' | translate">
              @if (bank.accounts.length === 0) {
                <div class="center-page__empty">
                  <span class="billing-empty__icon"><i class="pi pi-check-circle" aria-hidden="true"></i></span>
                  <p class="billing-empty__title">{{ 'reports.reconciliationCenter.allReconciled' | translate }}</p>
                </div>
              } @else {
                <table class="center-page__table">
                  <thead>
                    <tr>
                      <th>{{ 'reports.shared.bankAccount' | translate }}</th>
                      <th class="center-page__amount">{{ 'reports.reconciliationCenter.unmatchedTransactions' | translate }}</th>
                      <th class="center-page__amount">{{ 'reports.reconciliationCenter.unmatchedAmount' | translate }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (account of bank.accounts; track account.bankAccountId) {
                      <tr>
                        <td>{{ account.bankAccountCode }} -- {{ account.bankAccountName }}</td>
                        <td class="center-page__amount">{{ account.unmatchedTransactionCount }}</td>
                        <td class="center-page__amount">{{ account.unmatchedAmount | number: '1.2-2' }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              }
            </p-card>
          }
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './reconciliation-center.page.scss',
})
export class ReconciliationCenterPage {
  private readonly reconciliationCenterService = inject(ReconciliationCenterService);

  protected readonly center = signal<ReconciliationCenter | null>(null);
  protected readonly loading = signal(false);

  constructor() {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.reconciliationCenterService.get().subscribe({
      next: (center) => {
        this.center.set(center);
        this.loading.set(false);
      },
      error: () => {
        this.center.set(null);
        this.loading.set(false);
      },
    });
  }
}
