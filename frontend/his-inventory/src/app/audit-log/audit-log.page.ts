import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { AuditLogEntry } from './audit-log.models';
import { AuditLogService } from './audit-log.service';

/**
 * Admin-only cross-entity activity log: "who did what, when", gated by audit:log:read at the route
 * level (see app.routes.ts). Best-effort JSON summary only -- no field-level diff viewer, matching
 * the explicit scope of Phase 17. The raw old/new JSON, when present, is available as an expandable
 * row rather than a rendered diff.
 */
@Component({
  selector: 'his-inventory-audit-log-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, DatePipe, FormsModule, ButtonModule, DatePickerModule, InputTextModule, InventoryNavComponent, TableModule],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="audit-log">
        <header class="audit-log__header">
          <div>
            <h1>Activity Log</h1>
            <p class="audit-log__subtitle">Who did what, and when -- a cross-entity record of significant inventory actions.</p>
          </div>
        </header>

        <div class="audit-log__filters">
          <label class="audit-log__filter-field" for="audit-from-date">
            <span class="audit-log__filter-label">From</span>
            <p-datepicker
              inputId="audit-from-date"
              [ngModel]="fromDate()"
              (ngModelChange)="onFromDateChange($event)"
              dateFormat="yy-mm-dd"
              [showIcon]="true"
              [showTime]="true"
            />
          </label>

          <label class="audit-log__filter-field" for="audit-to-date">
            <span class="audit-log__filter-label">To</span>
            <p-datepicker
              inputId="audit-to-date"
              [ngModel]="toDate()"
              (ngModelChange)="onToDateChange($event)"
              dateFormat="yy-mm-dd"
              [showIcon]="true"
              [showTime]="true"
            />
          </label>

          <label class="audit-log__filter-field" for="audit-entity-name">
            <span class="audit-log__filter-label">Entity</span>
            <input
              id="audit-entity-name"
              pInputText
              type="text"
              placeholder="e.g. Warehouse"
              [ngModel]="entityName()"
              (ngModelChange)="onEntityNameChange($event)"
            />
          </label>

          <label class="audit-log__filter-field" for="audit-action">
            <span class="audit-log__filter-label">Action</span>
            <input
              id="audit-action"
              pInputText
              type="text"
              placeholder="e.g. CreateWarehouseCommand"
              [ngModel]="action()"
              (ngModelChange)="onActionChange($event)"
            />
          </label>
        </div>

        <div class="audit-log__card">
          <p-table [value]="entries()" [loading]="loading()" dataKey="id" styleClass="inventory-table" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>Date &amp; Time</th>
                <th>User</th>
                <th>Action</th>
                <th>Entity</th>
                <th>Summary</th>
              </tr>
            </ng-template>
            <ng-template #body let-entry>
              <tr>
                <td>{{ entry.occurredAtUtc | date: 'medium' }}</td>
                <td>{{ entry.userName || '—' }}</td>
                <td><span class="audit-log__action">{{ entry.action }}</span></td>
                <td>
                  @if (entry.entityName) {
                    <span class="audit-log__code">{{ entry.entityName }}</span>
                    @if (entry.entityId) {
                      <span class="audit-log__entity-id">{{ entry.entityId }}</span>
                    }
                  } @else {
                    —
                  }
                </td>
                <td>{{ entry.summary }}</td>
              </tr>
              @if (entry.oldValueJson || entry.newValueJson) {
                <tr class="audit-log__detail-row">
                  <td colspan="5">
                    <details>
                      <summary>View raw JSON</summary>
                      @if (entry.oldValueJson) {
                        <pre class="audit-log__json"><strong>Old:</strong> {{ entry.oldValueJson }}</pre>
                      }
                      @if (entry.newValueJson) {
                        <pre class="audit-log__json"><strong>New:</strong> {{ entry.newValueJson }}</pre>
                      }
                    </details>
                  </td>
                </tr>
              }
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="5">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-history" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">No activity recorded</p>
                    <p class="inventory-empty__subtitle">
                      Significant inventory actions (creating warehouses, posting stock, completing cycle counts, etc.) will appear here.
                    </p>
                  </div>
                </td>
              </tr>
            </ng-template>
          </p-table>

          @if (hasMore()) {
            <div class="audit-log__load-more">
              <p-button severity="secondary" [outlined]="true" label="Load More" [loading]="loading()" (onClick)="loadMore()" />
            </div>
          }
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './audit-log.page.scss',
})
export class AuditLogPage {
  private readonly auditLogService = inject(AuditLogService);
  private readonly toastService = inject(ToastService);

  protected readonly entries = signal<AuditLogEntry[]>([]);
  protected readonly loading = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly fromDate = signal<Date | null>(null);
  protected readonly toDate = signal<Date | null>(null);
  protected readonly entityName = signal<string | null>(null);
  protected readonly action = signal<string | null>(null);

  private nextCursor: string | null = null;

  constructor() {
    this.load();
  }

  protected onFromDateChange(date: Date | null): void {
    this.fromDate.set(date);
    this.load();
  }

  protected onToDateChange(date: Date | null): void {
    this.toDate.set(date);
    this.load();
  }

  protected onEntityNameChange(entityName: string): void {
    this.entityName.set(entityName || null);
    this.load();
  }

  protected onActionChange(action: string): void {
    this.action.set(action || null);
    this.load();
  }

  private currentFilters() {
    return {
      fromDate: this.fromDate()?.toISOString() ?? null,
      toDate: this.toDate()?.toISOString() ?? null,
      entityName: this.entityName(),
      action: this.action(),
    };
  }

  private load(): void {
    this.loading.set(true);
    this.nextCursor = null;

    this.auditLogService.list(this.currentFilters(), null).subscribe({
      next: (page) => {
        this.entries.set([...page.items]);
        this.hasMore.set(page.hasMore);
        this.nextCursor = page.nextCursor;
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load the activity log.');
        this.loading.set(false);
      },
    });
  }

  protected loadMore(): void {
    if (!this.nextCursor) {
      return;
    }

    this.loading.set(true);

    this.auditLogService.list(this.currentFilters(), this.nextCursor).subscribe({
      next: (page) => {
        this.entries.set([...this.entries(), ...page.items]);
        this.hasMore.set(page.hasMore);
        this.nextCursor = page.nextCursor;
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load more activity.');
        this.loading.set(false);
      },
    });
  }
}
