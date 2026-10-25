import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import {
  DataTableCellDirective, DataTableComponent, DataTableFiltersDirective, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { InputTextModule } from 'primeng/inputtext';
import { InventoryPageComponent } from '../shared/inventory-page.component';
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
  imports: [
    FormsModule,
    ButtonModule,
    DatePickerModule,
    InputTextModule,
    InventoryPageComponent,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
    TranslatePipe,
  ],
  // DatePipe is used from the `columns()` cell callback now (not the template).
  providers: [DatePipe],
  template: `
    <his-inventory-page [title]="'auditLog.title' | translate"
      [subtitle]="'auditLog.subtitle' | translate"
    >
        <gl-data-table
          [items]="entries()"
          [columns]="columns()"
          [loading]="loading()"
          [lazy]="false"
          [rowKey]="'id'"
          [showFiltersButton]="true"
          [activeFilterSummary]="activeFilterSummary()"
          (clearFilters)="clearFilters()"
        >
          <ng-template glFilters>
            <label class="audit-log__filter-field" for="audit-from-date">
              <span class="audit-log__filter-label">{{ 'auditLog.fromDate' | translate }}</span>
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
              <span class="audit-log__filter-label">{{ 'auditLog.toDate' | translate }}</span>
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
              <span class="audit-log__filter-label">{{ 'auditLog.entity' | translate }}</span>
              <input
                id="audit-entity-name"
                pInputText
                type="text"
                [placeholder]="'auditLog.entityPlaceholder' | translate"
                [ngModel]="entityName()"
                (ngModelChange)="onEntityNameChange($event)"
              />
            </label>

            <label class="audit-log__filter-field" for="audit-action">
              <span class="audit-log__filter-label">{{ 'auditLog.action' | translate }}</span>
              <input
                id="audit-action"
                pInputText
                type="text"
                [placeholder]="'auditLog.actionPlaceholder' | translate"
                [ngModel]="action()"
                (ngModelChange)="onActionChange($event)"
              />
            </label>
          </ng-template>

          <ng-template glCell="entity" let-entry>
            @if (entry.entityName) {
              <span class="audit-log__code">{{ entry.entityName }}</span>
              @if (entry.entityId) {
                <span class="audit-log__entity-id">{{ entry.entityId }}</span>
              }
            } @else {
              —
            }
          </ng-template>

          <ng-template glCell="summary" let-entry>
            {{ entry.summary }}
            @if (entry.oldValueJson || entry.newValueJson) {
              <details class="audit-log__detail">
                <summary>{{ 'auditLog.viewRawJson' | translate }}</summary>
                @if (entry.oldValueJson) {
                  <pre class="audit-log__json"><strong>{{ 'auditLog.old' | translate }}:</strong> {{ entry.oldValueJson }}</pre>
                }
                @if (entry.newValueJson) {
                  <pre class="audit-log__json"><strong>{{ 'auditLog.new' | translate }}:</strong> {{ entry.newValueJson }}</pre>
                }
              </details>
            }
          </ng-template>
        </gl-data-table>

        @if (hasMore()) {
          <div class="audit-log__load-more">
            <p-button severity="secondary" [outlined]="true" [label]="'auditLog.loadMore' | translate" [loading]="loading()" (onClick)="loadMore()" />
          </div>
        }
      </his-inventory-page>
  `,
  styleUrl: './audit-log.page.scss',
})
export class AuditLogPage {
  private readonly auditLogService = inject(AuditLogService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly datePipe = inject(DatePipe);

  /** The action code as words where the catalogue has them (HIS-045); the raw code otherwise, and always in the tooltip. */
  protected actionLabel(action: string): string {
    const key = `auditLog.actions.${action}`;
    const label = this.translate.instant(key);
    return label === key ? action : label;
  }

  protected readonly columns = computed<DataTableColumn<AuditLogEntry>[]>(() => {
    this.translate.currentLang();
    return [
      {
        key: 'dateAndTime',
        header: this.translate.instant('auditLog.dateAndTime'),
        alwaysVisible: true,
        cell: (row) => this.datePipe.transform(row.occurredAtUtc, 'medium') ?? '',
      },
      { key: 'user', header: this.translate.instant('auditLog.user'), cell: (row) => row.userName || '—' },
      { key: 'action', header: this.translate.instant('auditLog.action'), cell: (row) => this.actionLabel(row.action) },
      { key: 'entity', header: this.translate.instant('auditLog.entity'), exportable: false },
      { key: 'summary', header: this.translate.instant('auditLog.summary'), exportable: false },
    ];
  });

  protected readonly activeFilterSummary = computed(() => {
    const summary: string[] = [];
    if (this.fromDate()) summary.push(this.translate.instant('auditLog.fromDate'));
    if (this.toDate()) summary.push(this.translate.instant('auditLog.toDate'));
    const entityName = this.entityName();
    if (entityName) summary.push(entityName);
    const action = this.action();
    if (action) summary.push(action);
    return summary;
  });

  protected clearFilters(): void {
    this.fromDate.set(null);
    this.toDate.set(null);
    this.entityName.set(null);
    this.action.set(null);
    this.load();
  }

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
        this.toastService.error(this.translate.instant('auditLog.loadError'));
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
        this.toastService.error(this.translate.instant('auditLog.loadMoreError'));
        this.loading.set(false);
      },
    });
  }
}
