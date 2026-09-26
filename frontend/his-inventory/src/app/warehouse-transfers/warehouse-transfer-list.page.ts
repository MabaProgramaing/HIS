import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import {ConfirmDialogService, LocalizedNamePipe, PermissionService, ToastService} from '@greenland/his-shared';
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
import { WarehouseTransferSummary } from './warehouse-transfer.models';
import { WarehouseTransferService } from './warehouse-transfer.service';

@Component({
  selector: 'his-inventory-warehouse-transfer-list-page',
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
    <his-inventory-page [title]="'nav.warehouseTransfers' | translate"
      [subtitle]="'warehouseTransfers.list.subtitle' | translate"
    >
      @if (permissionService.hasPermission('inventory:transfers:write')) {
            <p-button
          actions icon="pi pi-plus" [label]="'warehouseTransfers.list.newButton' | translate" routerLink="/warehouse-transfers/new" />
          }

      <his-inventory-list-page
        [loading]="loading()"
        [resultCount]="transfers().length"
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
            <p-iconfield class="warehouse-transfer-list__search">
              <p-inputicon styleClass="pi pi-search" />
              <input
                pInputText
                [placeholder]="'warehouseTransfers.list.searchPlaceholder' | translate"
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
        </ng-container>

          <p-table [value]="transfers()" [loading]="loading()" dataKey="id" styleClass="inventory-table" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>{{ 'purchaseOrders.list.columnNumber' | translate }}</th>
                <th>{{ 'warehouseTransfers.list.source' | translate }}</th>
                <th>{{ 'warehouseTransfers.list.destination' | translate }}</th>
                <th>{{ 'warehouseTransfers.detail.reference' | translate }}</th>
                <th>{{ 'common.status' | translate }}</th>
                <th>{{ 'purchaseOrders.list.columnCreated' | translate }}</th>
                <th></th>
              </tr>
            </ng-template>
            <ng-template #body let-transfer>
              <tr (click)="open(transfer)" hisInventoryClickableRow (rowActivate)="open(transfer)" class="warehouse-transfer-list__row">
                <td>{{ transfer.number }}</td>
                <td>{{ transfer.sourceWarehouseName | localizedName: transfer.sourceWarehouseArabicName }}</td>
                <td>{{ transfer.destinationWarehouseName | localizedName: transfer.destinationWarehouseArabicName }}</td>
                <td>{{ transfer.referenceNumber || '—' }}</td>
                <td>
                  <p-tag
                    [severity]="transfer.status === 'Voided' ? 'danger' : 'success'"
                    [value]="(transfer.status === 'Voided' ? 'warehouseTransfers.list.statusVoided' : 'warehouseTransfers.list.statusCompleted') | translate"
                  />
                </td>
                <td>{{ transfer.createdAt | date: 'short' }}</td>
                <td (click)="$event.stopPropagation()">
                  @if (transfer.status === 'Completed' && permissionService.hasPermission('inventory:transfers:write')) {
                    <p-button
                      severity="danger"
                      [text]="true"
                      [loading]="voidingId() === transfer.id"
                      [label]="'warehouseTransfers.list.void' | translate"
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
                    <p class="inventory-empty__title">{{ 'warehouseTransfers.list.emptyTitle' | translate }}</p>
                    <p class="inventory-empty__subtitle">{{ 'warehouseTransfers.list.emptySubtitle' | translate }}</p>
                    @if (permissionService.hasPermission('inventory:transfers:write')) {
                      <p-button icon="pi pi-plus" [label]="'warehouseTransfers.list.createButton' | translate" routerLink="/warehouse-transfers/new" />
                    }
                  </div>
                </td>
              </tr>
            </ng-template>
          </p-table>
      </his-inventory-list-page>

      </his-inventory-page>
  `,
  styleUrl: './warehouse-transfer-list.page.scss',
})
export class WarehouseTransferListPage {
  private readonly warehouseTransferService = inject(WarehouseTransferService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  protected readonly permissionService = inject(PermissionService);

  protected readonly transfers = signal<WarehouseTransferSummary[]>([]);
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

    return chips;
  });

  protected readonly search = signal('');
  protected readonly warehouseId = signal<string | null>(null);
  protected readonly voidingId = signal<string | null>(null);

  protected readonly warehouseOptions = computed(() => this.warehouses());

  private readonly searchChanged = new Subject<string>();
  private nextCursor: string | null = null;

  /** The same list and filters the page loads, for the frame's Export CSV. */
  protected readonly exportRequest = computed<ListExportRequest>(() => ({
    path: '/inventory/warehouse-transfers',
    name: 'warehouse-transfers',
    params: { warehouseId: this.warehouseId() ?? undefined, search: this.search() || undefined },
  }));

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
      title: this.translate.instant('warehouseTransfers.list.voidConfirmTitle'),
      message: this.translate.instant('warehouseTransfers.list.voidConfirmMessage'),
      confirmLabel: this.translate.instant('warehouseTransfers.list.voidConfirmLabel'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.voidingId.set(transfer.id);

    this.warehouseTransferService.void(transfer.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('warehouseTransfers.list.voidedToast'));
        this.voidingId.set(null);
        this.load(true);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('warehouseTransfers.list.voidError'));
        this.voidingId.set(null);
      },
    });
  }

  protected clearFilters(): void {
    this.search.set('');
    this.warehouseId.set(null);
    this.load(true);
  }

  protected reload(): void {
    this.load(true);
  }

  private load(reset: boolean): void {
    this.loadError.set(null);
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
        this.totalCount.set(page.totalCount);
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set(this.translate.instant('warehouseTransfers.list.loadError'));
        this.loading.set(false);
      },
    });
  }
}
