import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { AppShellLayoutComponent, LocalizedNamePipe, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { SUPPLIER_RETURN_STATUSES, SupplierReturnStatus, SupplierReturnSummary } from './quality.models';
import { SupplierReturnService } from './quality.service';

type TagSeverity = 'success' | 'info' | 'warn' | 'danger' | 'secondary';

const STATUS_SEVERITY: Record<SupplierReturnStatus, TagSeverity> = {
  Draft: 'info',
  Completed: 'success',
  Cancelled: 'secondary',
};

@Component({
  selector: 'his-inventory-supplier-return-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    InventoryNavComponent,
    DatePipe,
    DecimalPipe,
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
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="supplier-return-list">
        <header class="supplier-return-list__header">
          <div>
            <h1>{{ 'nav.supplierReturns' | translate }}</h1>
            <p class="supplier-return-list__subtitle">{{ 'quality.supplierReturns.subtitle' | translate }}</p>
          </div>
        </header>

        <div class="supplier-return-list__filters">
          <p-iconfield class="supplier-return-list__search">
            <p-inputicon styleClass="pi pi-search" />
            <input
              pInputText
              [placeholder]="'quality.supplierReturns.searchPlaceholder' | translate"
              [ngModel]="search()"
              (ngModelChange)="onSearchChange($event)"
            />
          </p-iconfield>

          <p-select
            [ngModel]="statusFilter()"
            (ngModelChange)="onStatusFilterChange($event)"
            [options]="statusOptions()"
            optionLabel="label"
            optionValue="value"
            [showClear]="true"
            [placeholder]="'quality.supplierReturns.allStatuses' | translate"
          />
        </div>

        <div class="supplier-return-list__card">
          <p-table [value]="returns()" [loading]="loading()" dataKey="id" styleClass="inventory-table" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>{{ 'purchaseOrders.list.columnNumber' | translate }}</th>
                <th>{{ 'common.supplier' | translate }}</th>
                <th>{{ 'common.warehouse' | translate }}</th>
                <th>{{ 'quality.supplierReturns.reason' | translate }}</th>
                <th>{{ 'common.quantity' | translate }}</th>
                <th>{{ 'common.status' | translate }}</th>
                <th>{{ 'quality.supplierReturns.completedAt' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-row>
              <tr (click)="open(row)" class="supplier-return-list__row">
                <td>{{ row.number }}</td>
                <td>{{ row.supplierName | localizedName: row.supplierArabicName }}</td>
                <td>{{ row.warehouseName | localizedName: row.warehouseArabicName }}</td>
                <td>{{ 'quality.returnReason.' + row.reason | translate }}</td>
                <td>{{ row.totalQuantity | number: '1.0-4' }}</td>
                <td>
                  <p-tag [severity]="severity(row.status)" [value]="'quality.returnStatus.' + row.status | translate" />
                </td>
                <td>{{ row.completedAt ? (row.completedAt | date: 'short') : '—' }}</td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="7">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-replay" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">{{ 'quality.supplierReturns.emptyTitle' | translate }}</p>
                    <p class="inventory-empty__subtitle">{{ 'quality.supplierReturns.emptySubtitle' | translate }}</p>
                  </div>
                </td>
              </tr>
            </ng-template>
          </p-table>
        </div>

        @if (hasMore()) {
          <div class="supplier-return-list__load-more">
            <p-button
              severity="secondary"
              [outlined]="true"
              [loading]="loading()"
              [label]="'items.list.loadMore' | translate"
              (onClick)="loadMore()"
            />
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './supplier-return-list.page.scss',
})
export class SupplierReturnListPage {
  private readonly supplierReturnService = inject(SupplierReturnService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);

  protected readonly returns = signal<SupplierReturnSummary[]>([]);
  protected readonly search = signal('');
  protected readonly statusFilter = signal<SupplierReturnStatus | null>(null);
  protected readonly loading = signal(false);
  protected readonly hasMore = signal(false);

  protected readonly statusOptions = computed(() =>
    SUPPLIER_RETURN_STATUSES.map((value) => ({ value, label: this.translate.instant(`quality.returnStatus.${value}`) })),
  );

  private nextCursor: string | null = null;
  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    this.load(true);
  }

  protected onSearchChange(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = setTimeout(() => this.load(true), 300);
  }

  protected onStatusFilterChange(status: SupplierReturnStatus | null): void {
    this.statusFilter.set(status);
    this.load(true);
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected open(row: SupplierReturnSummary): void {
    this.router.navigate(['/supplier-returns', row.id]);
  }

  protected severity(status: SupplierReturnStatus): TagSeverity {
    return STATUS_SEVERITY[status];
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.returns.set([]);
    }

    this.loading.set(true);

    this.supplierReturnService.list(this.search() || null, this.nextCursor, this.statusFilter()).subscribe({
      next: (page) => {
        this.returns.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('quality.supplierReturns.loadError'));
        this.loading.set(false);
      },
    });
  }
}
