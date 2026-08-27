import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { INTEGRATION_HUB_EVENT_TYPES, INTEGRATION_HUB_STATUSES, IntegrationMessageLog } from './integration-hub.models';
import { IntegrationHubService } from './integration-hub.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-integration-hub-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, FormsModule, HrNavComponent, DatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="dashboard-page">
        <h1>Integration Hub</h1>
        <p class="dashboard-page__note">
          Read-only monitoring of every HR domain event dispatched toward another system (spec §137). Each row is one
          durably logged dispatch -- click a row to inspect its raw payload.
        </p>

        <div class="dashboard-page__filters">
          <label class="dashboard-page__field">
            Event Type
            <select class="dashboard-page__select" [ngModel]="eventType()" (ngModelChange)="onEventTypeChange($event)">
              <option [ngValue]="null">All event types</option>
              @for (t of eventTypes; track t) {
                <option [ngValue]="t">{{ t }}</option>
              }
            </select>
          </label>

          <label class="dashboard-page__field">
            Status
            <select class="dashboard-page__select" [ngModel]="status()" (ngModelChange)="onStatusChange($event)">
              <option [ngValue]="null">All statuses</option>
              @for (s of statuses; track s) {
                <option [ngValue]="s">{{ s }}</option>
              }
            </select>
          </label>

          <label class="dashboard-page__field">
            Correlation ID
            <input
              class="dashboard-page__select"
              type="text"
              placeholder="00000000-0000-0000-0000-000000000000"
              [ngModel]="correlationId()"
              (ngModelChange)="onCorrelationIdChange($event)"
            />
          </label>

          <label class="dashboard-page__field">
            From
            <input class="dashboard-page__select" type="date" [ngModel]="fromDate()" (ngModelChange)="onFromDateChange($event)" />
          </label>

          <label class="dashboard-page__field">
            To
            <input class="dashboard-page__select" type="date" [ngModel]="toDate()" (ngModelChange)="onToDateChange($event)" />
          </label>
        </div>

        @if (loading()) {
          <p class="dashboard-page__empty">Loading...</p>
        } @else if (messages().length === 0) {
          <p class="dashboard-page__empty">No integration messages found for the selected filters.</p>
        } @else {
          <div class="dashboard-page__table-wrap">
            <table class="dashboard-page__table">
              <thead>
                <tr>
                  <th></th>
                  <th>Occurred At</th>
                  <th>Event Type</th>
                  <th>Route</th>
                  <th>Status</th>
                  <th>Retries</th>
                  <th>Correlation ID</th>
                </tr>
              </thead>
              <tbody>
                @for (m of messages(); track m.id) {
                  <tr class="integration-hub-page__row" (click)="toggleExpanded(m)">
                    <td>{{ expandedId() === m.id ? '▾' : '▸' }}</td>
                    <td>{{ m.occurredAtUtc | date: 'medium' }}</td>
                    <td>{{ m.eventType }}</td>
                    <td>{{ m.sourceSystem }} → {{ m.targetSystem }}</td>
                    <td>
                      <span class="dashboard-page__badge" [class.dashboard-page__badge--danger]="isUnhealthy(m)">{{ m.status }}</span>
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
              <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">Previous</gl-button>
              <span class="integration-hub-page__pager-label">Page {{ pageNumber() }} of {{ totalPages() }} ({{ totalCount() }} total)</span>
              <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">Next</gl-button>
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
          this.toastService.error(err?.title ?? 'Failed to load integration hub messages.');
          this.loading.set(false);
        },
      });
  }
}
