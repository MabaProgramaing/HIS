import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ConfirmDialogService, PermissionService, ToastService } from '@greenland/his-shared';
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
import { WarehouseTransferSummary } from './warehouse-transfer.models';
import { WarehouseTransferService } from './warehouse-transfer.service';

@Component({
  selector: 'his-inventory-warehouse-transfer-list-page',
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

      <div class="warehouse-transfer-list">
        <header class="warehouse-transfer-list__header">
          <div>
            <h1>Warehouse Transfers</h1>
            <p class="warehouse-transfer-list__subtitle">Move stock between warehouses. Transfers post immediately.</p>
          </div>
          @if (permissionService.hasPermission('inventory:transfers:write')) {
            <p-button icon="pi pi-plus" label="New Transfer" routerLink="/warehouse-transfers/new" />
          }
        </header>

        <div class="inventory-kpi-grid">
          <div class="inventory-kpi-card">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-arrow-right-arrow-left" aria-hidden="true"></i></span>
              Total Transfers
            </span>
            <span class="inventory-kpi-card__value">{{ kpis().total }}</span>
          </div>
        </div>

        <div class="warehouse-transfer-list__filters">
          <p-iconfield class="warehouse-transfer-list__search">
            <p-inputicon styleClass="pi pi-search" />
            <input
              pInputText
              placeholder="Search by transfer number..."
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
        </div>

        <div class="warehouse-transfer-list__card">
          <p-table [value]="transfers()" [loading]="loading()" dataKey="id" styleClass="inventory-table" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>Number</th>
                <th>Source</th>
                <th>Destination</th>
                <th>Reference</th>
                <th>Status</th>
                <th>Created</th>
                <th></th>
              </tr>
            </ng-template>
            <ng-template #body let-transfer>
              <tr (click)="open(transfer)" class="warehouse-transfer-list__row">
                <td>{{ transfer.number }}</td>
                <td>{{ transfer.sourceWarehouseName }}</td>
                <td>{{ transfer.destinationWarehouseName }}</td>
                <td>{{ transfer.referenceNumber || '—' }}</td>
                <td><p-tag [severity]="transfer.status === 'Voided' ? 'danger' : 'success'" [value]="transfer.status" /></td>
                <td>{{ transfer.createdAt | date: 'short' }}</td>
                <td (click)="$event.stopPropagation()">
                  @if (transfer.status === 'Completed' && permissionService.hasPermission('inventory:transfers:write')) {
                    <p-button
                      severity="danger"
                      [text]="true"
                      [loading]="voidingId() === transfer.id"
                      label="Void"
                      (onClick)="voidTransfer(transfer)"
                    />
                  }
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="7">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-arrow-right-arrow-left" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">No warehouse transfers found</p>
                    <p class="inventory-empty__subtitle">Move stock between warehouses to see transfers here.</p>
                    @if (permissionService.hasPermission('inventory:transfers:write')) {
                      <p-button icon="pi pi-plus" label="Create Transfer" routerLink="/warehouse-transfers/new" />
                    }
                  </div>
                </td>
              </tr>
            </ng-template>
          </p-table>
        </div>

        @if (hasMore()) {
          <div class="warehouse-transfer-list__load-more">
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
  styleUrl: './warehouse-transfer-list.page.scss',
})
export class WarehouseTransferListPage {
  private readonly warehouseTransferService = inject(WarehouseTransferService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly router = inject(Router);
  protected readonly permissionService = inject(PermissionService);

  protected readonly transfers = signal<WarehouseTransferSummary[]>([]);
  protected readonly warehouses = signal<Warehouse[]>([]);
  protected readonly loading = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly search = signal('');
  protected readonly warehouseId = signal<string | null>(null);
  protected readonly voidingId = signal<string | null>(null);

  protected readonly warehouseOptions = computed(() => this.warehouses());

  protected readonly kpis = computed(() => ({ total: this.transfers().length }));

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

  protected onSearchChange(search: string): void {
    this.searchChanged.next(search);
  }

  protected onWarehouseChange(warehouseId: string | null): void {
    this.warehouseId.set(warehouseId);
    this.load(true);
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected open(transfer: WarehouseTransferSummary): void {
    this.router.navigate(['/warehouse-transfers', transfer.id]);
  }

  protected async voidTransfer(transfer: WarehouseTransferSummary): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: 'Void warehouse transfer',
      message: 'This posts a reversing entry, it does not delete the transfer. Continue?',
      confirmLabel: 'Void Transfer',
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.voidingId.set(transfer.id);

    this.warehouseTransferService.void(transfer.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Warehouse transfer voided.');
        this.voidingId.set(null);
        this.load(true);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? 'Failed to void warehouse transfer.');
        this.voidingId.set(null);
      },
    });
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.transfers.set([]);
    }

    this.loading.set(true);

    this.warehouseTransferService.list(this.warehouseId(), this.nextCursor, this.search() || null).subscribe({
      next: (page) => {
        this.transfers.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load warehouse transfers.');
        this.loading.set(false);
      },
    });
  }
}
