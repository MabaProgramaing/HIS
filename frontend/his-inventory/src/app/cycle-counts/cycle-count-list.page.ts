import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { Subject, debounceTime } from 'rxjs';
import { ButtonModule } from 'primeng/button';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';
import { CycleCountStatus, CycleCountSummary } from './cycle-count.models';
import { CycleCountService } from './cycle-count.service';

const STATUS_OPTIONS: { label: string; value: CycleCountStatus }[] = [
  { label: 'Planned', value: 'Planned' },
  { label: 'In Progress', value: 'InProgress' },
  { label: 'Completed', value: 'Completed' },
  { label: 'Cancelled', value: 'Cancelled' },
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
    AppShellLayoutComponent,
    RouterLink,
    InventoryNavComponent,
    DatePipe,
    FormsModule,
    ButtonModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    SelectModule,
    TableModule,
    TagModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="cycle-count-list">
        <header class="cycle-count-list__header">
          <div>
            <h1>Cycle Counts</h1>
            <p class="cycle-count-list__subtitle">Plan and run physical stock counts, and post variances back to the ledger.</p>
          </div>
          @if (permissionService.hasPermission('inventory:cycle-counts:write')) {
            <p-button icon="pi pi-plus" label="New Cycle Count" routerLink="/cycle-counts/new" />
          }
        </header>

        <div class="inventory-kpi-grid">
          <div class="inventory-kpi-card">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-list-check" aria-hidden="true"></i></span>
              Total Cycle Counts
            </span>
            <span class="inventory-kpi-card__value">{{ kpis().total }}</span>
          </div>
        </div>

        <div class="cycle-count-list__filters">
          <p-iconfield class="cycle-count-list__search">
            <p-inputicon styleClass="pi pi-search" />
            <input
              pInputText
              placeholder="Search by cycle count number..."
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
            placeholder="All warehouses"
            [showClear]="true"
          />

          <p-select
            [options]="statusOptions"
            optionLabel="label"
            optionValue="value"
            [ngModel]="status()"
            (ngModelChange)="onStatusChange($event)"
            [ngModelOptions]="{ standalone: true }"
            placeholder="All statuses"
            [showClear]="true"
          />
        </div>

        <div class="cycle-count-list__card">
          <p-table [value]="cycleCounts()" [loading]="loading()" dataKey="id" styleClass="inventory-table" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>Number</th>
                <th>Warehouse</th>
                <th>Scheduled Date</th>
                <th>Lines</th>
                <th>Status</th>
                <th>Created</th>
              </tr>
            </ng-template>
            <ng-template #body let-cycleCount>
              <tr (click)="open(cycleCount)" class="cycle-count-list__row">
                <td>{{ cycleCount.number }}</td>
                <td>{{ cycleCount.warehouseName }}</td>
                <td>{{ cycleCount.scheduledDate | date: 'mediumDate' }}</td>
                <td>{{ cycleCount.lineCount }}</td>
                <td><p-tag [severity]="statusSeverity(cycleCount.status)" [value]="cycleCount.status" /></td>
                <td>{{ cycleCount.createdAt | date: 'short' }}</td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="6">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-list-check" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">No cycle counts found</p>
                    <p class="inventory-empty__subtitle">Plan a physical stock count to see it here.</p>
                    @if (permissionService.hasPermission('inventory:cycle-counts:write')) {
                      <p-button icon="pi pi-plus" label="Create Cycle Count" routerLink="/cycle-counts/new" />
                    }
                  </div>
                </td>
              </tr>
            </ng-template>
          </p-table>
        </div>

        @if (hasMore()) {
          <div class="cycle-count-list__load-more">
            <p-button
              severity="secondary"
              [outlined]="true"
              [loading]="loading()"
              label="Load more"
              (onClick)="loadMore()"
            />
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './cycle-count-list.page.scss',
})
export class CycleCountListPage {
  private readonly cycleCountService = inject(CycleCountService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  protected readonly permissionService = inject(PermissionService);

  protected readonly statusOptions = STATUS_OPTIONS;

  protected readonly cycleCounts = signal<CycleCountSummary[]>([]);
  protected readonly warehouses = signal<Warehouse[]>([]);
  protected readonly loading = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly search = signal('');
  protected readonly warehouseId = signal<string | null>(null);
  protected readonly status = signal<CycleCountStatus | null>(null);

  protected readonly warehouseOptions = computed(() => this.warehouses());

  protected readonly kpis = computed(() => ({ total: this.cycleCounts().length }));

  private readonly searchChanged = new Subject<string>();
  private nextCursor: string | null = null;

  constructor() {
    this.warehouseService.list().subscribe((warehouses) => this.warehouses.set(warehouses));
    this.load(true);

    this.searchChanged.pipe(debounceTime(300)).subscribe((search) => {
      this.search.set(search);
      this.load(true);
    });
  }

  protected statusSeverity(status: CycleCountStatus): 'info' | 'warn' | 'success' | 'danger' {
    return STATUS_SEVERITY[status];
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

  private load(reset: boolean): void {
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
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load cycle counts.');
        this.loading.set(false);
      },
    });
  }
}
