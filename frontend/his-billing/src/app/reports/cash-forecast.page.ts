import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent } from '@greenland/his-shared';
import { CardModule } from 'primeng/card';
import { InputTextModule } from 'primeng/inputtext';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { CashForecast } from './cash-forecast.models';
import { CashForecastService } from './cash-forecast.service';

function today(): string {
  return new Date().toISOString().slice(0, 10);
}

@Component({
  selector: 'his-billing-cash-forecast-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, BillingNavComponent, DecimalPipe, FormsModule, CardModule, InputTextModule],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="cf-page">
        <header class="cf-page__header">
          <div>
            <h1>Cash Forecast</h1>
            <p class="cf-page__subtitle">Spec §32 Treasury: current cash position across bank accounts, plus a forward-looking forecast bucketing every open Sales/Purchase Invoice balance by days until its own due date -- the mirror of AR/AP Aging's own backward-looking overdue buckets. A snapshot as of the date below, not tied to a fiscal period.</p>
          </div>
        </header>

        <p-card>
          <label class="cf-page__field">
            As Of
            <input pInputText [ngModel]="asOfDate()" (ngModelChange)="onAsOfDateChange($event)" placeholder="YYYY-MM-DD" />
          </label>
        </p-card>

        @if (loading()) {
          <p-card>
            <p class="cf-page__subtitle">Loading...</p>
          </p-card>
        } @else if (forecast() === null) {
          <p-card>
            <p class="cf-page__subtitle">Failed to load the forecast.</p>
          </p-card>
        } @else {
          <p-card [header]="'Cash Position -- as of ' + forecast()!.asOfDate">
            <div class="cf-page__stats">
              <div class="cf-page__stat">
                <span class="cf-page__stat-label">Current Cash Position</span>
                <span class="cf-page__stat-value">{{ forecast()!.currentCashPosition === null ? 'Restricted' : (forecast()!.currentCashPosition | number: '1.2-2') }}</span>
              </div>
              <div class="cf-page__stat">
                <span class="cf-page__stat-label">Projected after 30 Days</span>
                <span class="cf-page__stat-value">{{ forecast()!.projected === null ? 'Restricted' : (forecast()!.projected!.after30Days | number: '1.2-2') }}</span>
              </div>
              <div class="cf-page__stat">
                <span class="cf-page__stat-label">Projected after 60 Days</span>
                <span class="cf-page__stat-value">{{ forecast()!.projected === null ? 'Restricted' : (forecast()!.projected!.after60Days | number: '1.2-2') }}</span>
              </div>
              <div class="cf-page__stat">
                <span class="cf-page__stat-label">Projected after 90 Days</span>
                <span class="cf-page__stat-value">{{ forecast()!.projected === null ? 'Restricted' : (forecast()!.projected!.after90Days | number: '1.2-2') }}</span>
              </div>
            </div>

            @if (forecast()!.bankPositions.length === 0) {
              <div class="cf-page__empty">
                <p class="billing-empty__subtitle">No active bank accounts yet.</p>
              </div>
            } @else {
              <div class="cf-page__table-wrap">
                <table class="cf-page__table">
                  <thead>
                    <tr>
                      <th>Bank Account</th>
                      <th class="cf-page__amount">Book Balance</th>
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

          <p-card header="Scheduled Receipts / Payments / Net Cash Flow">
            <div class="cf-page__table-wrap">
              <table class="cf-page__table">
                <thead>
                  <tr>
                    <th></th>
                    <th class="cf-page__amount">Overdue</th>
                    <th class="cf-page__amount">0-30 Days</th>
                    <th class="cf-page__amount">31-60 Days</th>
                    <th class="cf-page__amount">61-90 Days</th>
                    <th class="cf-page__amount">90+ Days</th>
                    <th class="cf-page__amount">Total</th>
                  </tr>
                </thead>
                <tbody>
                  <tr>
                    <td>Scheduled Receipts</td>
                    <td class="cf-page__amount">{{ forecast()!.scheduledReceipts.overdue | number: '1.2-2' }}</td>
                    <td class="cf-page__amount">{{ forecast()!.scheduledReceipts.due0To30 | number: '1.2-2' }}</td>
                    <td class="cf-page__amount">{{ forecast()!.scheduledReceipts.due31To60 | number: '1.2-2' }}</td>
                    <td class="cf-page__amount">{{ forecast()!.scheduledReceipts.due61To90 | number: '1.2-2' }}</td>
                    <td class="cf-page__amount">{{ forecast()!.scheduledReceipts.dueOver90 | number: '1.2-2' }}</td>
                    <td class="cf-page__amount">{{ forecast()!.scheduledReceipts.total | number: '1.2-2' }}</td>
                  </tr>
                  <tr>
                    <td>Scheduled Payments</td>
                    <td class="cf-page__amount">{{ forecast()!.scheduledPayments.overdue | number: '1.2-2' }}</td>
                    <td class="cf-page__amount">{{ forecast()!.scheduledPayments.due0To30 | number: '1.2-2' }}</td>
                    <td class="cf-page__amount">{{ forecast()!.scheduledPayments.due31To60 | number: '1.2-2' }}</td>
                    <td class="cf-page__amount">{{ forecast()!.scheduledPayments.due61To90 | number: '1.2-2' }}</td>
                    <td class="cf-page__amount">{{ forecast()!.scheduledPayments.dueOver90 | number: '1.2-2' }}</td>
                    <td class="cf-page__amount">{{ forecast()!.scheduledPayments.total | number: '1.2-2' }}</td>
                  </tr>
                  <tr class="cf-page__totals-row">
                    <td>Net Cash Flow</td>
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
