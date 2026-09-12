import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import {LocalizedNamePipe, PermissionService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { Subject, debounceTime } from 'rxjs';
import { ButtonModule } from 'primeng/button';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryListPageComponent } from '../shared/inventory-list-page.component';
import { ListExportRequest } from '../shared/list-export.service';
import { ClickableRowDirective } from '../shared/clickable-row.directive';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';
import { CycleCountStatus, CycleCountSummary } from './cycle-count.models';
import { CycleCountService } from './cycle-count.service';

const STATUS_KEYS: { key: string; value: CycleCountStatus }[] = [
  { key: 'cycleCounts.list.statusPlanned', value: 'Planned' },
  { key: 'cycleCounts.list.statusInProgress', value: 'InProgress' },
  { key: 'cycleCounts.list.statusCompleted', value: 'Completed' },
  { key: 'cycleCounts.list.statusCancelled', value: 'Cancelled' },
];

const STATUS_SEVERITY: Record<CycleCountStatus, 'info' | 'warn' | 'success' | 'danger'> = {
  Planned: 'info',
  InProgress: 'warn',
  Completed: 'success',
  Cancelled: 'danger',
};

@Component({
  selector: 'his-inventory-cycle-count-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ClickableRowDirective,
    RouterLink,
    InventoryPageComponent,
    InventoryListPageComponent,
    DatePipe,
    FormsModule,
    ButtonModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    SelectModule,
    TableModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <his-inventory-page [title]="'nav.cycleCounts' | translate"
      [subtitle]="'cycleCounts.list.subtitle' | translate"
    >
      @if (permissionService.hasPermission('inventory:cycle-counts:write')) {
            <p-button
          actions icon="pi pi-plus" [label]="'cycleCounts.list.newButton' | translate" routerLink="/cycle-counts/new" />
          }

      <his-inventory-list-page
        [loading]="loading()"
        [resultCount]="cycleCounts().length"
        [totalCount]="totalCount()"
        [hasMore]="hasMore()"
        [error]="loadError()"
        [filterSummary]="filterSummary()"
        [exportRequest]="exportRequest()"
        (loadMore)="loadMore()"
        (retry)="reload()"
        (clearFilters)="clearFilters()"
      >
        <ng-container filters>
            <p-iconfield class="cycle-count-list__search">
              <p-inputicon styleClass="pi pi-search" />
              <input
                pInputText
                [placeholder]="'cycleCounts.list.searchPlaceholder' | translate"
                [ngModel]="search()"
                (ngModelChange)="onSearchChange($event)"
                [ngModelOptions]="{ standalone: true }"
              />
            </p-iconfield>

            <p-select
              [options]="warehouseOptions()"
              optionLabel="name"
              optionValue="id"
              [ngModel]="warehouseId()"
              (ngModelChange)="onWarehouseChange($event)"
              [ngModelOptions]="{ standalone: true }"
              [placeholder]="'stockOverview.allWarehouses' | translate"
              [showClear]="true"
            />

            <p-select
              [options]="statusOptions"
              optionLabel="label"
              optionValue="value"
              [ngModel]="status()"
              (ngModelChange)="onStatusChange($event)"
              [ngModelOptions]="{ standalone: true }"
              [placeholder]="'purchaseOrders.list.statusAll' | translate"
              [showClear]="true"
            />
        </ng-container>

          <p-table [value]="cycleCounts()" [loading]="loading()" dataKey="id" styleClass="inventory-table" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>{{ 'purchaseOrders.list.columnNumber' | translate }}</th>
                <th>{{ 'common.warehouse' | translate }}</th>
                <th>{{ 'cycleCounts.form.scheduledDate' | translate }}</th>
                <th>{{ 'cycleCounts.list.columnLines' | translate }}</th>
                <th>{{ 'common.status' | translate }}</th>
                <th>{{ 'purchaseOrders.list.columnCreated' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-cycleCount>
              <tr (click)="open(cycleCount)" hisInventoryClickableRow (rowActivate)="open(cycleCount)" class="cycle-count-list__row">
                <td>{{ cycleCount.number }}</td>
                <td>{{ cycleCount.warehouseName | localizedName: cycleCount.warehouseArabicName }}</td>
                <td>{{ cycleCount.scheduledDate | date: 'mediumDate' }}</td>
                <td>{{ cycleCount.lineCount }}</td>
                <td><p-tag [severity]="statusSeverity(cycleCount.status)" [value]="statusLabel(cycleCount.status)" /></td>
                <td>{{ cycleCount.createdAt | date: 'short' }}</td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="6">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-list-check" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">{{ 'cycleCounts.list.emptyTitle' | translate }}</p>
                    <p class="inventory-empty__subtitle">{{ 'cycleCounts.list.emptySubtitle' | translate }}</p>
                    @if (permissionService.hasPermission('inventory:cycle-counts:write')) {
                      <p-button icon="pi pi-plus" [label]="'cycleCounts.form.createButton' | translate" routerLink="/cycle-counts/new" />
                    }
                  </div>
                </td>
              </tr>
            </ng-template>
          </p-table>
      </his-inventory-list-page>

      </his-inventory-page>
  `,
  styleUrl: './cycle-count-list.page.scss',
})
export class CycleCountListPage {
  private readonly cycleCountService = inject(CycleCountService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  protected readonly permissionService = inject(PermissionService);

  protected readonly statusOptions = STATUS_KEYS.map((option) => ({
    label: this.translate.instant(option.key),
    value: option.value,
  }));

  protected readonly cycleCounts = signal<CycleCountSummary[]>([]);
  protected readonly warehouses = signal<Warehouse[]>([]);
  protected readonly loading = signal(false);
  protected readonly hasMore = signal(false);

  /** How many rows match the filters in total, now that the API reports it. */
  protected readonly totalCount = signal<number | undefined>(undefined);

  /**
   * A failed load in place of the table, with a retry. As a toast it vanished and left an
   * empty table behind, which reads exactly like "there is nothing here".
   */
  protected readonly loadError = signal<string | null>(null);

  /** What is narrowing the list, so a short list is explicable without re-reading each control. */
  protected readonly filterSummary = computed(() => {
    const chips: string[] = [];

    if (this.search()) {
      chips.push(`${this.translate.instant('common.search')}: ${this.search()}`);
    }

    const warehouseId = this.warehouseId();
    if (warehouseId) {
      const name = this.warehouses().find((w) => w.id === warehouseId)?.name;
      chips.push(`${this.translate.instant('common.warehouse')}: ${name ?? warehouseId}`);
    }

    const status = this.status();
    if (status) {
      chips.push(`${this.translate.instant('common.status')}: ${this.translate.instant('cycleCounts.status.' + status)}`);
    }

    return chips;
  });

  protected readonly search = signal('');
  protected readonly warehouseId = signal<string | null>(null);
  protected readonly status = signal<CycleCountStatus | null>(null);

  protected readonly warehouseOptions = computed(() => this.warehouses());

  private readonly searchChanged = new Subject<string>();
  private nextCursor: string | null = null;

  /** The same list and filters the page loads, for the frame's Export CSV. */
  protected readonly exportRequest = computed<ListExportRequest>(() => ({
    path: '/inventory/cycle-counts',
    name: 'cycle-counts',
    params: { warehouseId: this.warehouseId() ?? undefined, status: this.status() ?? undefined, search: this.search() || undefined },
  }));

  constructor() {
    this.warehouseService.list().subscribe((warehouses) => this.warehouses.set(warehouses));
    this.load(true);

    this.searchChanged.pipe(debounceTime(300)).subscribe((search) => {
      this.search.set(search);
      this.load(true);
    });
  }

  private readonly statusLabelKeyByValue: Record<CycleCountStatus, string> = {
    Planned: 'cycleCounts.list.statusPlanned',
    InProgress: 'cycleCounts.list.statusInProgress',
    Completed: 'cycleCounts.list.statusCompleted',
    Cancelled: 'cycleCounts.list.statusCancelled',
  };

  protected statusSeverity(status: CycleCountStatus): 'info' | 'warn' | 'success' | 'danger' {
    return STATUS_SEVERITY[status];
  }

  protected statusLabel(status: CycleCountStatus): string {
    return this.translate.instant(this.statusLabelKeyByValue[status]);
  }

  protected onSearchChange(search: string): void {
    this.searchChanged.next(search);
  }

  protected onWarehouseChange(warehouseId: string | null): void {
    this.warehouseId.set(warehouseId);
    this.load(true);
  }

  protected onStatusChange(status: CycleCountStatus | null): void {
    this.status.set(status);
    this.load(true);
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected open(cycleCount: CycleCountSummary): void {
    this.router.navigate(['/cycle-counts', cycleCount.id]);
  }

  protected clearFilters(): void {
    this.search.set('');
    this.warehouseId.set(null);
    this.status.set(null);
    this.load(true);
  }

  protected reload(): void {
    this.load(true);
  }

  private load(reset: boolean): void {
    this.loadError.set(null);
    if (reset) {
      this.nextCursor = null;
      this.cycleCounts.set([]);
    }

    this.loading.set(true);

    this.cycleCountService.list(this.warehouseId(), this.status(), this.nextCursor, this.search() || null).subscribe({
      next: (page) => {
        this.cycleCounts.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.totalCount.set(page.totalCount);
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set(this.translate.instant('cycleCounts.list.loadError'));
        this.loading.set(false);
      },
    });
  }
}
