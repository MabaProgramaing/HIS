import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AppShellLayoutComponent } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { TagModule } from 'primeng/tag';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { BillingAlerts, BillingAlertsService } from './alerts.service';

/** Where each kind of item is worked on. An alert whose items have no screen (or no items) just shows its text. */
const SCREEN_FOR: Record<string, string> = {
  SalesInvoice: '/sales-invoices',
  PurchaseInvoice: '/purchase-invoices',
  Customer: '/customers',
  Cheque: '/cheques',
  JournalEntry: '/journal-entries',
};

@Component({
  selector: 'his-billing-alerts-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonModule, CardModule, CurrencyPipe, DatePipe, RouterLink, TagModule, BillingNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="alerts-page">
        <header class="alerts-page__header">
          <div>
            <h1>Alerts</h1>
            <p class="alerts-page__subtitle">
              What needs attention in Billing right now. Worked out from live data each time, so an alert goes away the moment its
              cause is dealt with. You only see what you have access to.
            </p>
          </div>
          <p-button severity="secondary" [outlined]="true" icon="pi pi-refresh" label="Refresh" [loading]="loading()" (onClick)="load()" />
        </header>

        @if (result(); as data) {
          @if (data.alerts.length === 0) {
            <p-card>
              <div class="alerts-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-check-circle" aria-hidden="true"></i></span>
                <p class="billing-empty__title">Nothing needs attention</p>
                <p class="billing-empty__subtitle">Checked {{ data.generatedAt | date: 'medium' }}.</p>
              </div>
            </p-card>
          }

          @for (alert of data.alerts; track alert.type) {
            <p-card>
              <ng-template #header>
                <div class="alerts-page__card-header">
                  <span class="alerts-page__card-title">{{ alert.title }}</span>
                  <span class="alerts-page__badges">
                    <p-tag [severity]="alert.severity === 'High' ? 'danger' : 'warn'" [value]="alert.severity" />
                    <p-tag severity="secondary" [value]="alert.count + (alert.count === 1 ? ' item' : ' items')" />
                  </span>
                </div>
              </ng-template>

              <p class="alerts-page__detail">
                {{ alert.detail }}
                @if (alert.amount !== null) {
                  <strong> {{ alert.amount | currency }} at stake.</strong>
                }
              </p>

              @if (alert.items.length > 0) {
                <ul class="alerts-page__items">
                  @for (item of alert.items; track $index) {
                    <li>
                      <span class="alerts-page__item-label">
                        @if (screenFor(item.referenceType); as screen) {
                          <a [routerLink]="screen">{{ item.label }}</a>
                        } @else {
                          {{ item.label }}
                        }
                      </span>
                      <span class="alerts-page__item-detail">{{ item.detail }}</span>
                      @if (item.amount !== null) {
                        <span class="alerts-page__item-amount">{{ item.amount | currency }}</span>
                      }
                    </li>
                  }
                </ul>
                @if (alert.count > alert.items.length) {
                  <p class="alerts-page__more">and {{ alert.count - alert.items.length }} more.</p>
                }
              }
            </p-card>
          }
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './alerts.page.scss',
})
export class AlertsPage {
  private readonly alertsService = inject(BillingAlertsService);

  protected readonly result = signal<BillingAlerts | null>(null);
  protected readonly loading = signal(false);

  constructor() {
    this.load();
  }

  protected screenFor(referenceType: string): string | null {
    return SCREEN_FOR[referenceType] ?? null;
  }

  protected load(): void {
    this.loading.set(true);

    this.alertsService.load().subscribe({
      next: (data) => {
        this.result.set(data);
        this.loading.set(false);
      },
      error: () => this.loading.set(false),
    });
  }
}
