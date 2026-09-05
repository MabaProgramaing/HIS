import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import {LanguageService, LocalizedNamePipe, PermissionService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryListPageComponent } from '../shared/inventory-list-page.component';
import { InventoryDrawerComponent } from '../shared/inventory-drawer.component';
import { IssueLine } from '../ledger/ledger.models';
import { LedgerService } from '../ledger/ledger.service';
import { Item } from '../items/item.models';
import { ItemService } from '../items/item.service';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';

@Component({
  selector: 'his-inventory-issues-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink,
    DatePipe,
    FormsModule,
    ButtonModule,
    DatePickerModule,
    InputTextModule,
    InventoryPageComponent,
    InventoryListPageComponent,
    InventoryDrawerComponent,
    SelectModule,
    TableModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <his-inventory-page [title]="'nav.issues' | translate"
      [subtitle]="'issuesList.subtitle' | translate"
    >
      @if (permissionService.hasPermission('inventory:ledger:write')) {
            <p-button
          actions icon="pi pi-arrow-up-right" [label]="'issues.form.issueStock' | translate" routerLink="/issues/new" />
          }

      <!-- Two of the six filters live in a drawer. Six controls in one bar wrapped to three rows on
           a 1280px screen and pushed the table below the fold, which is the opposite of what a
           filter is for. The dates go because they are the least-used and the widest; the count on
           the button says when they are doing something. -->
      <his-inventory-drawer [(visible)]="moreFiltersOpen" [header]="'common.moreFilters' | translate">

          <label class="issues-list__filter-field" for="issues-from-date">
            <span class="issues-list__filter-label">{{ 'auditLog.fromDate' | translate }}</span>
            <p-datepicker
              inputId="issues-from-date"
              [ngModel]="fromDate()"
              (ngModelChange)="onFromDateChange($event)"
              dateFormat="yy-mm-dd"
              [showIcon]="true"
            />
          </label>

          <label class="issues-list__filter-field" for="issues-to-date">
            <span class="issues-list__filter-label">{{ 'auditLog.toDate' | translate }}</span>
            <p-datepicker
              inputId="issues-to-date"
              [ngModel]="toDate()"
              (ngModelChange)="onToDateChange($event)"
              dateFormat="yy-mm-dd"
              [showIcon]="true"
            />
          </label>

      </his-inventory-drawer>

      <his-inventory-list-page
        [loading]="loading()"
        [resultCount]="issues().length"
        [totalCount]="totalCount()"
        [hasMore]="hasMore()"
        [error]="loadError()"
        [filterSummary]="filterSummary()"
        (loadMore)="loadMore()"
        (retry)="reload()"
        (clearFilters)="clearFilters()"
      >
        <ng-container filters>


            <label class="issues-list__filter-field" for="issues-warehouse">
              <span class="issues-list__filter-label">{{ 'common.warehouse' | translate }}</span>
              <p-select
                inputId="issues-warehouse"
                [options]="warehouseOptions()"
                optionLabel="label"
                optionValue="value"
                [ngModel]="warehouseId()"
                (ngModelChange)="onWarehouseChange($event)"
                [placeholder]="'stockOverview.allWarehouses' | translate"
              />
            </label>

            <label class="issues-list__filter-field" for="issues-department">
              <span class="issues-list__filter-label">{{ 'issues.form.department' | translate }}</span>
              <p-select
                inputId="issues-department"
                [options]="departmentOptions()"
                optionLabel="label"
                optionValue="value"
                [ngModel]="destinationWarehouseId()"
                (ngModelChange)="onDestinationWarehouseChange($event)"
                [placeholder]="'issuesList.allDepartments' | translate"
              />
            </label>

            <label class="issues-list__filter-field" for="issues-item">
              <span class="issues-list__filter-label">{{ 'common.item' | translate }}</span>
              <p-select
                inputId="issues-item"
                [options]="itemOptions()"
                optionLabel="label"
                optionValue="value"
                filter="true"
                filterBy="label"
                [ngModel]="itemId()"
                (ngModelChange)="onItemChange($event)"
                [placeholder]="'issuesList.allItems' | translate"
              />
            </label>

            <label class="issues-list__filter-field" for="issues-executed-by">
              <span class="issues-list__filter-label">{{ 'issuesList.executedBy' | translate }}</span>
              <input
                pInputText
                id="issues-executed-by"
                [ngModel]="executedBy()"
                (ngModelChange)="onExecutedByChange($event)"
                [placeholder]="'issuesList.executedByPlaceholder' | translate"
              />
            </label>

          <p-button
            severity="secondary"
            [outlined]="true"
            icon="pi pi-sliders-h"
            [label]="'common.moreFilters' | translate"
            [badge]="drawerFilterCount() ? drawerFilterCount().toString() : undefined"
            (onClick)="moreFiltersOpen.set(true)"
          />

            <p-button
              severity="secondary"
              [outlined]="true"
              icon="pi pi-download"
              [label]="'common.exportCsv' | translate"
              [disabled]="issues().length === 0"
              (onClick)="exportIssuesCsv()"
            />
        </ng-container>


          <p-table [value]="issues()" [loading]="loading()" dataKey="id" styleClass="inventory-table" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>{{ 'auditLog.dateAndTime' | translate }}</th>
                <th>{{ 'common.item' | translate }}</th>
                <th>{{ 'common.warehouse' | translate }}</th>
                <th class="inventory-numeric">{{ 'common.quantity' | translate }}</th>
                <th>{{ 'issues.form.department' | translate }}</th>
                <th>{{ 'issuesList.lotExpiry' | translate }}</th>
                <th>{{ 'issues.form.reason' | translate }}</th>
                <th>{{ 'issuesList.executedBy' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-issue>
              <tr>
                <td>{{ issue.createdAt | date: 'medium' }}</td>
                <td>
                  <span class="issues-list__code">{{ issue.itemCode }}</span>
                  <span class="issues-list__item-name">{{ issue.itemName | localizedName: issue.itemArabicName }}</span>
                </td>
                <td>{{ issue.warehouseCode }} — {{ issue.warehouseName | localizedName: issue.warehouseArabicName }}</td>
                <td class="inventory-numeric">{{ issue.quantity }}</td>
                <td>{{ destinationLabel(issue) }}</td>
                <td>
                  @if (issue.lotNumber || issue.expiryDate) {
                    {{ issue.lotNumber || '—' }}
                    @if (issue.expiryDate) {
                      ({{ 'issuesList.expAbbrev' | translate }} {{ issue.expiryDate | date: 'yyyy-MM-dd' }})
                    }
                  } @else {
                    —
                  }
                </td>
                <td>{{ issue.reasonCode || '—' }}</td>
                <td>{{ issue.createdBy || '—' }}</td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="8">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-arrow-up-right" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">{{ 'issuesList.emptyTitle' | translate }}</p>
                    <p class="inventory-empty__subtitle">
                      {{ 'issuesList.emptySubtitle' | translate }}
                    </p>
                  </div>
                </td>
              </tr>
            </ng-template>
          </p-table>
      </his-inventory-list-page>
    </his-inventory-page>
  `,
  styleUrl: './issues-list.page.scss',
})
export class IssuesListPage {
  private readonly ledgerService = inject(LedgerService);
  private readonly itemService = inject(ItemService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly translate = inject(TranslateService);
  private readonly languageService = inject(LanguageService);
  protected readonly permissionService = inject(PermissionService);

  protected readonly issues = signal<IssueLine[]>([]);
  protected readonly loading = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly moreFiltersOpen = signal(false);

  /** How many rows match the filters in total, now that the API reports it. */
  protected readonly totalCount = signal<number | undefined>(undefined);

  /**
   * A failed load in place of the table, with a retry. As a toast it vanished and left an empty
   * table behind, which reads exactly like "nothing was issued in this period".
   */
  protected readonly loadError = signal<string | null>(null);

  /** How many of the drawer's filters are set, so the button can say so without being opened. */
  protected readonly drawerFilterCount = computed(() => (this.fromDate() ? 1 : 0) + (this.toDate() ? 1 : 0));

  /** What is narrowing the list, so a short list is explicable without re-reading each control. */
  protected readonly filterSummary = computed(() => {
    const chips: string[] = [];
    const label = (key: string) => this.translate.instant(key);

    if (this.fromDate()) {
      chips.push(`${label('auditLog.fromDate')}: ${this.fromDate()?.toLocaleDateString()}`);
    }

    if (this.toDate()) {
      chips.push(`${label('auditLog.toDate')}: ${this.toDate()?.toLocaleDateString()}`);
    }

    const warehouse = this.warehouseOptions().find((o) => o.value === this.warehouseId());
    if (warehouse) {
      chips.push(`${label('common.warehouse')}: ${warehouse.label}`);
    }

    const department = this.departmentOptions().find((o) => o.value === this.destinationWarehouseId());
    if (department) {
      chips.push(`${label('issues.form.department')}: ${department.label}`);
    }

    const item = this.itemOptions().find((o) => o.value === this.itemId());
    if (item) {
      chips.push(`${label('common.item')}: ${item.label}`);
    }

    if (this.executedBy()) {
      chips.push(`${label('issuesList.executedBy')}: ${this.executedBy()}`);
    }

    return chips;
  });

  protected clearFilters(): void {
    this.fromDate.set(null);
    this.toDate.set(null);
    this.warehouseId.set(null);
    this.destinationWarehouseId.set(null);
    this.itemId.set(null);
    this.executedBy.set('');
    this.load();
  }

  protected reload(): void {
    this.load();
  }

  protected readonly fromDate = signal<Date | null>(null);
  protected readonly toDate = signal<Date | null>(null);
  protected readonly warehouseId = signal<string | null>(null);
  protected readonly destinationWarehouseId = signal<string | null>(null);
  protected readonly itemId = signal<string | null>(null);
  protected readonly executedBy = signal<string | null>(null);
  protected readonly warehouseOptions = signal<{ label: string; value: string | null }[]>([
    { label: this.translate.instant('stockOverview.allWarehouses'), value: null },
  ]);
  protected readonly departmentOptions = signal<{ label: string; value: string | null }[]>([
    { label: this.translate.instant('issuesList.allDepartments'), value: null },
  ]);
  protected readonly itemOptions = signal<{ label: string; value: string | null }[]>([
    { label: this.translate.instant('issuesList.allItems'), value: null },
  ]);

  private nextCursor: string | null = null;

  constructor() {
    this.warehouseService.list().subscribe((warehouses: Warehouse[]) => {
      this.warehouseOptions.set([
        { label: this.translate.instant('stockOverview.allWarehouses'), value: null },
        ...warehouses.map((w) => ({ label: `${w.code} — ${w.name}`, value: w.id })),
      ]);
      this.departmentOptions.set([
        { label: this.translate.instant('issuesList.allDepartments'), value: null },
        ...warehouses
          .filter((w) => w.type === 'DepartmentalStore')
          .map((w) => ({ label: `${w.code} — ${w.name}`, value: w.id })),
      ]);
    });

    this.itemService.list(null, null, 200).subscribe((page) => {
      this.itemOptions.set([
        { label: this.translate.instant('issuesList.allItems'), value: null },
        ...page.items.map((item: Item) => ({ label: `${item.code} — ${item.name}`, value: item.id })),
      ]);
    });

    this.load();
  }

  private toDateOnlyString(date: Date | null): string | null {
    if (!date) {
      return null;
    }
    const year = date.getFullYear();
    const month = String(date.getMonth() + 1).padStart(2, '0');
    const day = String(date.getDate()).padStart(2, '0');
    return `${year}-${month}-${day}`;
  }

  protected onFromDateChange(date: Date | null): void {
    this.fromDate.set(date);
    this.load();
  }

  protected onToDateChange(date: Date | null): void {
    this.toDate.set(date);
    this.load();
  }

  protected onWarehouseChange(warehouseId: string | null): void {
    this.warehouseId.set(warehouseId);
    this.load();
  }

  protected onDestinationWarehouseChange(destinationWarehouseId: string | null): void {
    this.destinationWarehouseId.set(destinationWarehouseId);
    this.load();
  }

  protected onItemChange(itemId: string | null): void {
    this.itemId.set(itemId);
    this.load();
  }

  protected onExecutedByChange(executedBy: string | null): void {
    this.executedBy.set(executedBy?.trim() || null);
    this.load();
  }

  protected destinationLabel(issue: IssueLine): string {
    if (issue.destinationWarehouseName) {
      const name =
        this.languageService.language() === 'ar' && issue.destinationWarehouseArabicName
          ? issue.destinationWarehouseArabicName
          : issue.destinationWarehouseName;
      return issue.destinationWarehouseCode ? `${issue.destinationWarehouseCode} — ${name}` : name;
    }
    return issue.referenceNumber || '—';
  }

  private currentFilters() {
    return {
      fromDate: this.toDateOnlyString(this.fromDate()),
      toDate: this.toDateOnlyString(this.toDate()),
      warehouseId: this.warehouseId(),
      itemId: this.itemId(),
      destinationWarehouseId: this.destinationWarehouseId(),
      executedBy: this.executedBy(),
    };
  }

  private load(): void {
    this.loadError.set(null);
    this.loading.set(true);
    this.nextCursor = null;

    this.ledgerService.listIssues(this.currentFilters(), null).subscribe({
      next: (page) => {
        this.issues.set([...page.items]);
        this.hasMore.set(page.hasMore);
        this.totalCount.set(page.totalCount);
        this.nextCursor = page.nextCursor;
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set(this.translate.instant('issuesList.loadError'));
        this.loading.set(false);
      },
    });
  }

  // Client-side only, matching the Ledger page's export -- no backend export endpoint exists, so
  // this builds a CSV from the rows already loaded/filtered in the table.
  protected exportIssuesCsv(): void {
    const rows = this.issues();
    if (rows.length === 0) {
      return;
    }

    const header = [
      this.translate.instant('auditLog.dateAndTime'),
      this.translate.instant('issuesList.csvItemCode'),
      this.translate.instant('issuesList.csvItemName'),
      this.translate.instant('issuesList.csvSourceWarehouse'),
      this.translate.instant('common.quantity'),
      this.translate.instant('issuesList.csvDestinationDepartment'),
      this.translate.instant('issuesList.csvLotNumber'),
      this.translate.instant('issuesList.csvExpiryDate'),
      this.translate.instant('issues.form.reason'),
      this.translate.instant('issuesList.executedBy'),
    ];
    const csvRows = rows.map((issue) => [
      new Date(issue.createdAt).toISOString(),
      issue.itemCode,
      issue.itemName,
      `${issue.warehouseCode} — ${issue.warehouseName}`,
      issue.quantity,
      this.destinationLabel(issue),
      issue.lotNumber || '',
      issue.expiryDate ? issue.expiryDate.slice(0, 10) : '',
      issue.reasonCode || '',
      issue.createdBy || '',
    ]);

    const escapeCell = (cell: unknown): string => {
      const value = String(cell);
      return /[",\n]/.test(value) ? `"${value.replace(/"/g, '""')}"` : value;
    };

    const csv = [header, ...csvRows].map((row) => row.map(escapeCell).join(',')).join('\n');
    const blob = new Blob([csv], { type: 'text/csv;charset=utf-8;' });
    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');

    link.href = url;
    link.download = `issues-${new Date().toISOString().slice(0, 10)}.csv`;
    link.click();
    URL.revokeObjectURL(url);
  }

  protected loadMore(): void {
    if (!this.nextCursor) {
      return;
    }

    this.loading.set(true);

    this.ledgerService.listIssues(this.currentFilters(), this.nextCursor).subscribe({
      next: (page) => {
        this.issues.set([...this.issues(), ...page.items]);
        this.hasMore.set(page.hasMore);
        this.nextCursor = page.nextCursor;
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set(this.translate.instant('issuesList.loadMoreError'));
        this.loading.set(false);
      },
    });
  }
}
