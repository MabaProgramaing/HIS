import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { DataTableCellDirective, DataTableComponent, PermissionService, type DataTableColumn } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryListPageComponent } from '../shared/inventory-list-page.component';
import { ListExportRequest } from '../shared/list-export.service';
import { RfqStatus, RfqSummary } from './rfq.models';
import { RfqService } from './rfq.service';

const STATUS_SEVERITY: Record<RfqStatus, 'secondary' | 'info' | 'success' | 'warn' | 'danger'> = {
  Draft: 'secondary',
  Sent: 'info',
  Closed: 'warn',
  Awarded: 'success',
  Cancelled: 'secondary',
};

const STATUS_OPTIONS: (RfqStatus | null)[] = [null, 'Draft', 'Sent', 'Closed', 'Awarded', 'Cancelled'];

/** P52: requests for quotation list (spec §6.3). */
@Component({
  selector: 'his-inventory-rfq-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink,
    InventoryPageComponent,
    InventoryListPageComponent,
    DataTableCellDirective,
    DataTableComponent,
    FormsModule,
    ButtonModule,
    SelectModule,
    TagModule,
    TranslatePipe,
  ],
  // DatePipe is also injected directly for the table's `columns()` cell callbacks.
  providers: [DatePipe],
  template: `
    <his-inventory-page [title]="'rfqs.title' | translate"
      [subtitle]="'rfqs.subtitle' | translate"
    >
      @if (permissionService.hasPermission('inventory:rfqs:write')) {
        <p-button actions icon="pi pi-plus" [label]="'rfqs.newButton' | translate" routerLink="/rfqs/new" />
      }

      <his-inventory-list-page
        [loading]="loading()"
        [resultCount]="rfqs().length"
        [error]="loadError()"
        [filterSummary]="filterSummary()"
        [exportRequest]="exportRequest()"
        (retry)="reload()"
        (clearFilters)="clearFilters()"
      >
        <ng-container filters>
          <div class="inventory-field">
            <label for="rfq-status">{{ 'common.status' | translate }}</label>
            <p-select
              inputId="rfq-status"
              [options]="statusOptions"
              [ngModel]="statusFilter()"
              (ngModelChange)="onStatusChange($event)"
              [placeholder]="'rfqs.allStatuses' | translate"
            >
              <ng-template #selectedItem let-v>{{ v ? ('rfqStatus.' + v | translate) : ('rfqs.allStatuses' | translate) }}</ng-template>
              <ng-template #item let-v>{{ v ? ('rfqStatus.' + v | translate) : ('rfqs.allStatuses' | translate) }}</ng-template>
            </p-select>
          </div>
        </ng-container>

        <gl-data-table
          [items]="rfqs()"
          [columns]="columns()"
          [loading]="loading()"
          [lazy]="false"
          [rowKey]="'id'"
          [clickableRows]="true"
          (rowClick)="open($event)"
        >
          <ng-template glCell="status" let-row>
            <p-tag [severity]="severity(row.status)" [value]="'rfqStatus.' + row.status | translate" />
          </ng-template>
        </gl-data-table>
      </his-inventory-list-page>
    </his-inventory-page>
  `,
  styleUrl: './rfqs.page.scss',
})
export class RfqListPage {
  private readonly rfqService = inject(RfqService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  private readonly datePipe = inject(DatePipe);
  protected readonly permissionService = inject(PermissionService);

  protected readonly rfqs = signal<RfqSummary[]>([]);
  protected readonly statusFilter = signal<RfqStatus | null>(null);
  protected readonly statusOptions = STATUS_OPTIONS;
  protected readonly loading = signal(false);

  /**
   * A load failure belongs in place of the table. As a toast it vanished after a few seconds
   * and left an empty table behind, which reads exactly like "there is nothing here".
   */
  protected readonly loadError = signal<string | null>(null);

  /** What is narrowing the list, so a short list is explicable without re-reading each control. */
  protected readonly filterSummary = computed(() => {
    const value = this.statusFilter();

    return value
      ? [`${this.translate.instant('common.status')}: ${this.translate.instant('rfqStatus.' + value)}`]
      : [];
  });


  /** The same list and filters the page loads, for the frame's Export CSV. */
  protected readonly exportRequest = computed<ListExportRequest>(() => ({
    path: '/inventory/rfqs',
    name: 'rfqs',
    params: { status: this.statusFilter() ?? undefined },
  }));

  protected readonly columns = computed<DataTableColumn<RfqSummary>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'number', header: this.translate.instant('rfqs.number'), alwaysVisible: true },
      { key: 'status', header: this.translate.instant('common.status') },
      { key: 'version', header: this.translate.instant('rfqs.version'), cell: (row) => `v${row.version}` },
      { key: 'lineCount', header: this.translate.instant('rfqs.lineCount'), cell: (row) => String(row.lineCount) },
      { key: 'responses', header: this.translate.instant('rfqs.responses'), cell: (row) => `${row.respondedCount} / ${row.invitedCount}` },
      {
        key: 'responseDueDate',
        header: this.translate.instant('rfqs.responseDue'),
        cell: (row) => (row.responseDueDate ? this.datePipe.transform(row.responseDueDate, 'yyyy-MM-dd') ?? '' : '—'),
      },
      { key: 'createdAt', header: this.translate.instant('common.createdAt'), cell: (row) => this.datePipe.transform(row.createdAt, 'medium') ?? '' },
    ];
  });

  constructor() {
    this.load();
  }

  protected severity(s: RfqStatus) {
    return STATUS_SEVERITY[s];
  }

  protected onStatusChange(s: RfqStatus | null): void {
    this.statusFilter.set(s);
    this.load();
  }

  protected open(r: RfqSummary): void {
    this.router.navigate(['/rfqs', r.id]);
  }

  protected clearFilters(): void {
    this.statusFilter.set(null);
    this.load();
  }

  protected reload(): void {
    this.load();
  }

  private load(): void {
    this.loading.set(true);
    this.loadError.set(null);
    this.rfqService.list(this.statusFilter()).subscribe({
      next: (list) => {
        this.rfqs.set(list);
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set(this.translate.instant('rfqs.loadError'));
        this.loading.set(false);
      },
    });
  }
}
