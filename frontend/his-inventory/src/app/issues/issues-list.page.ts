import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AppShellLayoutComponent, LanguageService, LocalizedNamePipe, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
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
    AppShellLayoutComponent,
    RouterLink,
    DatePipe,
    FormsModule,
    ButtonModule,
    DatePickerModule,
    InputTextModule,
    InventoryNavComponent,
    SelectModule,
    TableModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="issues-list">
        <header class="issues-list__header">
          <div>
            <h1>{{ 'nav.issues' | translate }}</h1>
            <p class="issues-list__subtitle">
              {{ 'issuesList.subtitle' | translate }}
            </p>
          </div>
          @if (permissionService.hasPermission('inventory:ledger:write')) {
            <p-button icon="pi pi-arrow-up-right" [label]="'issues.form.issueStock' | translate" routerLink="/issues/new" />
          }
        </header>

        <div class="issues-list__filters">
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
        </div>

        <div class="issues-list__toolbar">
          <p-button
            severity="secondary"
            [outlined]="true"
            icon="pi pi-download"
            [label]="'common.exportCsv' | translate"
            [disabled]="issues().length === 0"
            (onClick)="exportIssuesCsv()"
          />
        </div>

        <div class="issues-list__card">
          <p-table [value]="issues()" [loading]="loading()" dataKey="id" styleClass="inventory-table" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>{{ 'auditLog.dateAndTime' | translate }}</th>
                <th>{{ 'common.item' | translate }}</th>
                <th>{{ 'common.warehouse' | translate }}</th>
                <th class="issues-list__qty-col">{{ 'common.quantity' | translate }}</th>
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
                <td class="issues-list__qty-col">{{ issue.quantity }}</td>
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

          @if (hasMore()) {
            <div class="issues-list__load-more">
              <p-button severity="secondary" [outlined]="true" [label]="'auditLog.loadMore' | translate" [loading]="loading()" (onClick)="loadMore()" />
            </div>
          }
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './issues-list.page.scss',
})
export class IssuesListPage {
  private readonly ledgerService = inject(LedgerService);
  private readonly itemService = inject(ItemService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly languageService = inject(LanguageService);
  protected readonly permissionService = inject(PermissionService);

  protected readonly issues = signal<IssueLine[]>([]);
  protected readonly loading = signal(false);
  protected readonly hasMore = signal(false);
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
    this.loading.set(true);
    this.nextCursor = null;

    this.ledgerService.listIssues(this.currentFilters(), null).subscribe({
      next: (page) => {
        this.issues.set([...page.items]);
        this.hasMore.set(page.hasMore);
        this.nextCursor = page.nextCursor;
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('issuesList.loadError'));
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
        this.toastService.error(this.translate.instant('issuesList.loadMoreError'));
        this.loading.set(false);
      },
    });
  }
}
