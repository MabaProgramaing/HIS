import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, localDateKey } from '@greenland/his-shared';
import { CardModule } from 'primeng/card';
import { InputTextModule } from 'primeng/inputtext';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { CashForecast } from './cash-forecast.models';
import { CashForecastService } from './cash-forecast.service';

function today(): string {
  return localDateKey();
}

@Component({
  selector: 'his-billing-cash-forecast-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, BillingNavComponent, DecimalPipe, FormsModule, CardModule, InputTextModule, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="cf-page">
        <header class="cf-page__header">
          <div>
            <h1>{{ 'reports.cashForecast.title' | translate }}</h1>
            <p class="cf-page__subtitle">{{ 'reports.cashForecast.subtitle' | translate }}</p>
          </div>
        </header>

        <p-card>
          <label class="cf-page__field">
            {{ 'reports.shared.asOf' | translate }}
            <input pInputText [ngModel]="asOfDate()" (ngModelChange)="onAsOfDateChange($event)" placeholder="YYYY-MM-DD" />
          </label>
        </p-card>

        @if (loading()) {
          <p-card>
            <p class="cf-page__subtitle">{{ 'common.loading' | translate }}</p>
          </p-card>
        } @else if (forecast() === null) {
          <p-card>
            <p class="cf-page__subtitle">{{ 'reports.cashForecast.loadFailed' | translate }}</p>
          </p-card>
        } @else {
          <p-card [header]="'reports.cashForecast.cashPositionAsOf' | translate: { date: forecast()!.asOfDate }">
            <div class="cf-page__stats">
              <div class="cf-page__stat">
                <span class="cf-page__stat-label">{{ 'reports.cashForecast.currentCashPosition' | translate }}</span>
                <span class="cf-page__stat-value">{{ forecast()!.currentCashPosition === null ? ('reports.shared.restricted' | translate) : (forecast()!.currentCashPosition | number: '1.2-2') }}</span>
              </div>
              <div class="cf-page__stat">
                <span class="cf-page__stat-label">{{ 'reports.cashForecast.after30' | translate }}</span>
                <span class="cf-page__stat-value">{{ forecast()!.projected === null ? ('reports.shared.restricted' | translate) : (forecast()!.projected!.after30Days | number: '1.2-2') }}</span>
              </div>
              <div class="cf-page__stat">
                <span class="cf-page__stat-label">{{ 'reports.cashForecast.after60' | translate }}</span>
                <span class="cf-page__stat-value">{{ forecast()!.projected === null ? ('reports.shared.restricted' | translate) : (forecast()!.projected!.after60Days | number: '1.2-2') }}</span>
              </div>
              <div class="cf-page__stat">
                <span class="cf-page__stat-label">{{ 'reports.cashForecast.after90' | translate }}</span>
                <span class="cf-page__stat-value">{{ forecast()!.projected === null ? ('reports.shared.restricted' | translate) : (forecast()!.projected!.after90Days | number: '1.2-2') }}</span>
              </div>
            </div>

            @if (forecast()!.bankPositions.length === 0) {
              <div class="cf-page__empty">
                <p class="billing-empty__subtitle">{{ 'reports.cashForecast.noBankAccounts' | translate }}</p>
              </div>
            } @else {
              <div class="cf-page__table-wrap">
                <table class="cf-page__table">
                  <thead>
                    <tr>
                      <th>{{ 'reports.shared.bankAccount' | translate }}</th>
                      <th class="cf-page__amount">{{ 'reports.cashForecast.bookBalance' | translate }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (position of forecast()!.bankPositions; track position.bankAccountId) {
                      <tr>
                        <td>{{ position.code }} -- {{ position.name }}</td>
                        <td class="cf-page__amount">{{ position.bookBalance | number: '1.2-2' }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </p-card>

          <p-card [header]="'reports.cashForecast.scheduledHeader' | translate">
            <div class="cf-page__table-wrap">
              <table class="cf-page__table">
                <thead>
                  <tr>
                    <th></th>
                    <th class="cf-page__amount">{{ 'reports.cashForecast.overdue' | translate }}</th>
                    <th class="cf-page__amount">{{ 'reports.shared.days0To30' | translate }}</th>
                    <th class="cf-page__amount">{{ 'reports.shared.days31To60' | translate }}</th>
                    <th class="cf-page__amount">{{ 'reports.shared.days61To90' | translate }}</th>
                    <th class="cf-page__amount">{{ 'reports.shared.days90Plus' | translate }}</th>
                    <th class="cf-page__amount">{{ 'common.total' | translate }}</th>
                  </tr>
                </thead>
                <tbody>
                  <tr>
                    <td>{{ 'reports.cashForecast.scheduledReceipts' | translate }}</td>
                    <td class="cf-page__amount">{{ forecast()!.scheduledReceipts.overdue | number: '1.2-2' }}</td>
                    <td class="cf-page__amount">{{ forecast()!.scheduledReceipts.due0To30 | number: '1.2-2' }}</td>
                    <td class="cf-page__amount">{{ forecast()!.scheduledReceipts.due31To60 | number: '1.2-2' }}</td>
                    <td class="cf-page__amount">{{ forecast()!.scheduledReceipts.due61To90 | number: '1.2-2' }}</td>
                    <td class="cf-page__amount">{{ forecast()!.scheduledReceipts.dueOver90 | number: '1.2-2' }}</td>
                    <td class="cf-page__amount">{{ forecast()!.scheduledReceipts.total | number: '1.2-2' }}</td>
                  </tr>
                  <tr>
                    <td>{{ 'reports.cashForecast.scheduledPayments' | translate }}</td>
                    <td class="cf-page__amount">{{ forecast()!.scheduledPayments.overdue | number: '1.2-2' }}</td>
                    <td class="cf-page__amount">{{ forecast()!.scheduledPayments.due0To30 | number: '1.2-2' }}</td>
                    <td class="cf-page__amount">{{ forecast()!.scheduledPayments.due31To60 | number: '1.2-2' }}</td>
                    <td class="cf-page__amount">{{ forecast()!.scheduledPayments.due61To90 | number: '1.2-2' }}</td>
                    <td class="cf-page__amount">{{ forecast()!.scheduledPayments.dueOver90 | number: '1.2-2' }}</td>
                    <td class="cf-page__amount">{{ forecast()!.scheduledPayments.total | number: '1.2-2' }}</td>
                  </tr>
                  <tr class="cf-page__totals-row">
                    <td>{{ 'reports.cashForecast.netCashFlow' | translate }}</td>
                    <td class="cf-page__amount">{{ forecast()!.netCashFlow.overdue | number: '1.2-2' }}</td>
                    <td class="cf-page__amount">{{ forecast()!.netCashFlow.due0To30 | number: '1.2-2' }}</td>
                    <td class="cf-page__amount">{{ forecast()!.netCashFlow.due31To60 | number: '1.2-2' }}</td>
                    <td class="cf-page__amount">{{ forecast()!.netCashFlow.due61To90 | number: '1.2-2' }}</td>
                    <td class="cf-page__amount">{{ forecast()!.netCashFlow.dueOver90 | number: '1.2-2' }}</td>
                    <td class="cf-page__amount">{{ forecast()!.netCashFlow.total | number: '1.2-2' }}</td>
                  </tr>
                </tbody>
              </table>
            </div>
          </p-card>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './cash-forecast.page.scss',
})
export class CashForecastPage {
  private readonly cashForecastService = inject(CashForecastService);

  protected readonly asOfDate = signal(today());
  protected readonly forecast = signal<CashForecast | null>(null);
  protected readonly loading = signal(false);

  constructor() {
    this.load();
  }

  protected onAsOfDateChange(value: string): void {
    this.asOfDate.set(value);
    this.load();
  }

  private load(): void {
    this.loading.set(true);
    this.cashForecastService.get(this.asOfDate()).subscribe({
      next: (forecast) => {
        this.forecast.set(forecast);
        this.loading.set(false);
      },
      error: () => {
        this.forecast.set(null);
        this.loading.set(false);
      },
    });
  }
}
