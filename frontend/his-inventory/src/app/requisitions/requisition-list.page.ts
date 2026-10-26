import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { DataTableCellDirective, DataTableComponent, PermissionService, type DataTableColumn } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryListPageComponent } from '../shared/inventory-list-page.component';
import { ListExportRequest } from '../shared/list-export.service';
import { PurchaseRequisitionStatus, PurchaseRequisitionSummary } from './requisition.models';
import { RequisitionService } from './requisition.service';

const STATUS_SEVERITY: Record<PurchaseRequisitionStatus, 'secondary' | 'info' | 'success' | 'warn' | 'danger'> = {
  Draft: 'secondary',
  Submitted: 'info',
  PendingExternalApproval: 'warn',
  Approved: 'success',
  Rejected: 'danger',
  Returned: 'warn',
  Sourcing: 'info',
  Closed: 'secondary',
  Cancelled: 'secondary',
};

const STATUS_OPTIONS: (PurchaseRequisitionStatus | null)[] = [
  null,
  'Draft',
  'Submitted',
  'PendingExternalApproval',
  'Approved',
  'Rejected',
  'Returned',
  'Sourcing',
  'Closed',
  'Cancelled',
];

/** P51: purchase requisitions list (spec §6.1). */
@Component({
  selector: 'his-inventory-requisition-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    InventoryPageComponent,
    InventoryListPageComponent,
    RouterLink,
    FormsModule,
    ButtonModule,
    CheckboxModule,
    DataTableCellDirective,
    DataTableComponent,
    SelectModule,
    TagModule,
    TranslatePipe,
  ],
  // DatePipe/DecimalPipe are also injected directly for the table's `columns()` cell callbacks.
  providers: [DatePipe, DecimalPipe],
  template: `
    <his-inventory-page
      [title]="'requisitions.title' | translate"
      [subtitle]="'requisitions.subtitle' | translate"
    >
      @if (permissionService.hasPermission('inventory:requisitions:write')) {
        <p-button
          actions
          icon="pi pi-plus"
          [label]="'requisitions.newButton' | translate"
          routerLink="/requisitions/new"
        />
      }

      <his-inventory-list-page
        [loading]="loading()"
        [resultCount]="requisitions().length"
        [error]="loadError()"
        [filterSummary]="filterSummary()"
        [exportRequest]="exportRequest()"
        (retry)="reload()"
        (clearFilters)="clearFilters()"
      >
        <ng-container filters>
          <div class="inventory-field">
            <label for="req-status">{{ 'common.status' | translate }}</label>
            <p-select
              inputId="req-status"
              [options]="statusOptions"
              [ngModel]="statusFilter()"
              (ngModelChange)="onStatusChange($event)"
              [placeholder]="'requisitions.allStatuses' | translate"
            >
              <ng-template #selectedItem let-v>{{
                v ? ('requisitionStatus.' + v | translate) : ('requisitions.allStatuses' | translate)
              }}</ng-template>
              <ng-template #item let-v>{{
                v ? ('requisitionStatus.' + v | translate) : ('requisitions.allStatuses' | translate)
              }}</ng-template>
            </p-select>
          </div>

          <div class="inventory-checkbox">
            <p-checkbox inputId="req-mine" [ngModel]="mineOnly()" (ngModelChange)="onMineChange($event)" [binary]="true" />
            <label for="req-mine">{{ 'requisitions.mineOnly' | translate }}</label>
          </div>
        </ng-container>

        <gl-data-table
          [items]="requisitions()"
          [columns]="columns()"
          [loading]="loading()"
          [lazy]="false"
          [rowKey]="'id'"
          [clickableRows]="true"
          (rowClick)="open($event)"
        >
          <ng-template glCell="status" let-row>
            <p-tag [severity]="severity(row.status)" [value]="'requisitionStatus.' + row.status | translate" />
          </ng-template>
          <ng-template glCell="controlled" let-row>
            @if (row.hasControlledItem) {
              <p-tag severity="warn" [value]="'requisitions.controlled' | translate" />
            }
          </ng-template>
        </gl-data-table>
      </his-inventory-list-page>
    </his-inventory-page>
  `,
  styleUrl: './requisitions.page.scss',
})
export class RequisitionListPage {
  private readonly requisitionService = inject(RequisitionService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  private readonly datePipe = inject(DatePipe);
  private readonly decimalPipe = inject(DecimalPipe);
  protected readonly permissionService = inject(PermissionService);

  protected readonly requisitions = signal<PurchaseRequisitionSummary[]>([]);
  protected readonly statusFilter = signal<PurchaseRequisitionStatus | null>(null);
  protected readonly mineOnly = signal(false);
  protected readonly statusOptions = STATUS_OPTIONS;
  protected readonly loading = signal(false);

  /**
   * A load failure belongs in place of the table. As a toast it vanished after a few seconds and
   * left an empty table behind, which reads exactly like "you have no requisitions".
   */
  protected readonly loadError = signal<string | null>(null);

  /** What is narrowing the list, so a short list is explicable without re-reading each control. */
  protected readonly filterSummary = computed(() => {
    const chips: string[] = [];
    const status = this.statusFilter();

    if (status) {
      chips.push(`${this.translate.instant('common.status')}: ${this.translate.instant('requisitionStatus.' + status)}`);
    }

    if (this.mineOnly()) {
      chips.push(this.translate.instant('requisitions.mineOnly'));
    }

    return chips;
  });

  /** The same list and filters the page loads, for the frame's Export CSV. */
  protected readonly exportRequest = computed<ListExportRequest>(() => ({
    path: '/inventory/requisitions',
    name: 'requisitions',
    params: { status: this.statusFilter() ?? undefined, mineOnly: this.mineOnly() || undefined },
  }));

  protected readonly columns = computed<DataTableColumn<PurchaseRequisitionSummary>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'number', header: this.translate.instant('requisitions.number'), alwaysVisible: true },
      { key: 'status', header: this.translate.instant('common.status') },
      { key: 'priority', header: this.translate.instant('requisitions.priority'), cell: (row) => this.translate.instant('requisitionPriority.' + row.priority) },
      { key: 'controlled', header: this.translate.instant('requisitions.controlled'), exportable: false },
      {
        key: 'estimatedTotal',
        header: this.translate.instant('requisitions.estimatedTotal'),
        cell: (row) => this.decimalPipe.transform(row.estimatedTotal, '1.2-2') ?? '',
      },
      { key: 'createdAt', header: this.translate.instant('common.createdAt'), cell: (row) => this.datePipe.transform(row.createdAt, 'medium') ?? '' },
    ];
  });

  constructor() {
    this.load();
  }

  protected severity(s: PurchaseRequisitionStatus) {
    return STATUS_SEVERITY[s];
  }

  protected onStatusChange(s: PurchaseRequisitionStatus | null): void {
    this.statusFilter.set(s);
    this.load();
  }

  protected onMineChange(v: boolean): void {
    this.mineOnly.set(v);
    this.load();
  }

  protected clearFilters(): void {
    this.statusFilter.set(null);
    this.mineOnly.set(false);
    this.load();
  }

  protected reload(): void {
    this.load();
  }

  protected open(r: PurchaseRequisitionSummary): void {
    this.router.navigate(['/requisitions', r.id]);
  }

  private load(): void {
    this.loading.set(true);
    this.loadError.set(null);

    this.requisitionService.list(this.statusFilter(), null, this.mineOnly()).subscribe({
      next: (list) => {
        this.requisitions.set(list);
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set(this.translate.instant('requisitions.loadError'));
        this.loading.set(false);
      },
    });
  }
}
