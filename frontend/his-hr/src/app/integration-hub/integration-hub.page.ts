import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { INTEGRATION_HUB_EVENT_TYPES, INTEGRATION_HUB_STATUSES, IntegrationMessageLog } from './integration-hub.models';
import { IntegrationHubService } from './integration-hub.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-integration-hub-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, FormsModule, HrNavComponent, DatePipe, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="dashboard-page">
        <h1>{{ 'integrationHub.title' | translate }}</h1>
        <p class="dashboard-page__note">
          {{ 'integrationHub.note' | translate }}
        </p>

        <div class="dashboard-page__filters">
          <label class="dashboard-page__field">
            {{ 'integrationHub.eventTypeLabel' | translate }}
            <select class="dashboard-page__select" [ngModel]="eventType()" (ngModelChange)="onEventTypeChange($event)">
              <option [ngValue]="null">{{ 'integrationHub.allEventTypes' | translate }}</option>
              @for (t of eventTypes; track t) {
                <option [ngValue]="t">{{ ('integrationHub.eventTypes.' + eventTypeKey(t)) | translate }}</option>
              }
            </select>
          </label>

          <label class="dashboard-page__field">
            {{ 'common.status' | translate }}
            <select class="dashboard-page__select" [ngModel]="status()" (ngModelChange)="onStatusChange($event)">
              <option [ngValue]="null">{{ 'integrationHub.allStatuses' | translate }}</option>
              @for (s of statuses; track s) {
                <option [ngValue]="s">{{ ('integrationHub.statuses.' + statusKey(s)) | translate }}</option>
              }
            </select>
          </label>

          <label class="dashboard-page__field">
            {{ 'integrationHub.correlationId' | translate }}
            <input
              class="dashboard-page__select"
              type="text"
              [placeholder]="'integrationHub.correlationIdPlaceholder' | translate"
              [ngModel]="correlationId()"
              (ngModelChange)="onCorrelationIdChange($event)"
            />
          </label>

          <label class="dashboard-page__field">
            {{ 'integrationHub.from' | translate }}
            <input class="dashboard-page__select" type="date" [ngModel]="fromDate()" (ngModelChange)="onFromDateChange($event)" />
          </label>

          <label class="dashboard-page__field">
            {{ 'integrationHub.to' | translate }}
            <input class="dashboard-page__select" type="date" [ngModel]="toDate()" (ngModelChange)="onToDateChange($event)" />
          </label>
        </div>

        @if (loading()) {
          <p class="dashboard-page__empty">{{ 'integrationHub.loading' | translate }}</p>
        } @else if (messages().length === 0) {
          <p class="dashboard-page__empty">{{ 'integrationHub.noResults' | translate }}</p>
        } @else {
          <div class="dashboard-page__table-wrap">
            <table class="dashboard-page__table">
              <thead>
                <tr>
                  <th></th>
                  <th>{{ 'integrationHub.occurredAt' | translate }}</th>
                  <th>{{ 'integrationHub.eventTypeLabel' | translate }}</th>
                  <th>{{ 'integrationHub.route' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
                  <th>{{ 'integrationHub.retries' | translate }}</th>
                  <th>{{ 'integrationHub.correlationId' | translate }}</th>
                </tr>
              </thead>
              <tbody>
                @for (m of messages(); track m.id) {
                  <tr class="integration-hub-page__row" (click)="toggleExpanded(m)">
                    <td>{{ expandedId() === m.id ? '▾' : '▸' }}</td>
                    <td>{{ m.occurredAtUtc | date: 'medium' }}</td>
                    <td>{{ ('integrationHub.eventTypes.' + eventTypeKey(m.eventType)) | translate }}</td>
                    <td>{{ m.sourceSystem }} → {{ m.targetSystem }}</td>
                    <td>
                      <span class="dashboard-page__badge" [class.dashboard-page__badge--danger]="isUnhealthy(m)">{{
                        ('integrationHub.statuses.' + statusKey(m.status)) | translate
                      }}</span>
                    </td>
                    <td>{{ m.retryCount }}</td>
                    <td [title]="m.correlationId">{{ m.correlationId.slice(0, 8) }}</td>
                  </tr>
                  @if (expandedId() === m.id) {
                    <tr class="integration-hub-page__detail-row">
                      <td colspan="7">
                        @if (m.errorMessage) {
                          <p class="dashboard-page__cell--danger">{{ m.errorMessage }}</p>
                        }
                        <pre class="integration-hub-page__payload">{{ formatPayload(m.payload) }}</pre>
                      </td>
                    </tr>
                  }
                }
              </tbody>
            </table>
          </div>

          @if (totalCount() > 0) {
            <div class="integration-hub-page__pager">
              <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">{{ 'common.previous' | translate }}</gl-button>
              <span class="integration-hub-page__pager-label">{{
                translate.instant('integrationHub.pagerLabel', { page: pageNumber(), total: totalPages(), count: totalCount() })
              }}</span>
              <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">{{ 'common.next' | translate }}</gl-button>
            </div>
          }
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrls: ['../workforce-planning/workforce-planning.page.scss', './integration-hub.page.scss'],
})
export class IntegrationHubPage {
  private readonly integrationHubService = inject(IntegrationHubService);
  private readonly toastService = inject(ToastService);
  protected readonly translate = inject(TranslateService);

  protected readonly eventTypes = INTEGRATION_HUB_EVENT_TYPES;
  protected readonly statuses = INTEGRATION_HUB_STATUSES;

  protected readonly eventType = signal<string | null>(null);
  protected readonly status = signal<string | null>(null);
  protected readonly correlationId = signal<string | null>(null);
  protected readonly fromDate = signal<string | null>(null);
  protected readonly toDate = signal<string | null>(null);

  protected readonly messages = signal<IntegrationMessageLog[]>([]);
  protected readonly expandedId = signal<string | null>(null);
  protected readonly loading = signal(false);

  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly totalPages = signal(1);

  constructor() {
    this.load();
  }

  protected eventTypeKey(type: string): string {
    return type.charAt(0).toLowerCase() + type.slice(1);
  }

  protected statusKey(status: string): string {
    return status.charAt(0).toLowerCase() + status.slice(1);
  }

  protected onEventTypeChange(value: string | null): void {
    this.eventType.set(value);
    this.pageNumber.set(1);
    this.load();
  }

  protected onStatusChange(value: string | null): void {
    this.status.set(value);
    this.pageNumber.set(1);
    this.load();
  }

  protected onCorrelationIdChange(value: string): void {
    this.correlationId.set(value.trim() === '' ? null : value.trim());
    this.pageNumber.set(1);
    this.load();
  }

  protected onFromDateChange(value: string): void {
    this.fromDate.set(value === '' ? null : value);
    this.pageNumber.set(1);
    this.load();
  }

  protected onToDateChange(value: string): void {
    this.toDate.set(value === '' ? null : value);
    this.pageNumber.set(1);
    this.load();
  }

  protected toggleExpanded(message: IntegrationMessageLog): void {
    this.expandedId.set(this.expandedId() === message.id ? null : message.id);
  }

  protected formatPayload(payload: string): string {
    try {
      return JSON.stringify(JSON.parse(payload), null, 2);
    } catch {
      return payload;
    }
  }

  protected isUnhealthy(message: IntegrationMessageLog): boolean {
    return message.status === 'Failed' || message.status === 'DeadLettered';
  }

  protected previousPage(): void {
    if (this.pageNumber() > 1) {
      this.pageNumber.update((page) => page - 1);
      this.load();
    }
  }

  protected nextPage(): void {
    if (this.pageNumber() < this.totalPages()) {
      this.pageNumber.update((page) => page + 1);
      this.load();
    }
  }

  private load(): void {
    this.loading.set(true);

    this.integrationHubService
      .list(this.eventType(), this.status(), this.correlationId(), this.fromDate(), this.toDate(), this.pageNumber(), PAGE_SIZE)
      .subscribe({
        next: (page) => {
          this.messages.set([...page.items]);
          this.totalCount.set(page.totalCount);
          this.totalPages.set(Math.max(page.totalPages, 1));
          this.expandedId.set(null);
          this.loading.set(false);
        },
        error: (err) => {
          this.toastService.error(err?.title ?? this.translate.instant('integrationHub.toast.loadFailed'));
          this.loading.set(false);
        },
      });
  }
}
