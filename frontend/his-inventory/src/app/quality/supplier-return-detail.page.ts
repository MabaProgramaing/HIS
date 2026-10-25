import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {
  ConfirmDialogService, DataTableCellDirective, DataTableComponent, LocalizedNamePipe, PermissionService,
  ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { SkeletonModule } from 'primeng/skeleton';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryDetailPageComponent } from '../shared/inventory-detail-page.component';
import { RecordActionsComponent } from '../shared/record-actions.component';
import { RecordActions } from '../shared/record-actions';
import { SupplierReturn, SupplierReturnLine, SupplierReturnStatus } from './quality.models';
import { SupplierReturnService } from './quality.service';

type TagSeverity = 'success' | 'info' | 'warn' | 'danger' | 'secondary';

const STATUS_SEVERITY: Record<SupplierReturnStatus, TagSeverity> = {
  Draft: 'info',
  Completed: 'success',
  Cancelled: 'secondary',
};

@Component({
  selector: 'his-inventory-supplier-return-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink,
    InventoryPageComponent,
    InventoryDetailPageComponent,
    RecordActionsComponent,
    SkeletonModule,
    TabsModule,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    CardModule,
    DataTableCellDirective,
    DataTableComponent,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  // DecimalPipe is also injected directly for the lines table's `lineColumns()` cell callback.
  providers: [DecimalPipe],
  template: `
    <his-inventory-page bare>
      @if (loading()) {
        <div class="inventory-skeleton" aria-busy="true">
          <p-skeleton height="2rem" width="18rem" />
          <p-skeleton height="4rem" />
          <p-skeleton height="20rem" />
        </div>
      } @else if (supplierReturn(); as supplierReturn) {
        <his-inventory-detail-page
          [title]="supplierReturn.number"
          backLink="/supplier-returns"
          [backLabel]="'nav.supplierReturns' | translate"
        >
          <span detail-subtitle>
            {{ supplierReturn.supplierName | localizedName: supplierReturn.supplierArabicName }}
            &middot; {{ 'quality.returnReason.' + supplierReturn.reason | translate }}
          </span>

          <p-tag
            detail-status
            [severity]="severity(supplierReturn.status)"
            [value]="'quality.returnStatus.' + supplierReturn.status | translate"
          />

          <his-inventory-record-actions detail-actions [actions]="actions()" />

          <ng-container detail-facts>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'common.warehouse' | translate }}</span>
              <span class="inventory-facts__value">
                {{ supplierReturn.warehouseName | localizedName: supplierReturn.warehouseArabicName }}
              </span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'common.quantity' | translate }}</span>
              <span class="inventory-facts__value">{{ supplierReturn.totalQuantity | number: '1.0-4' }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'quality.supplierReturns.totalValue' | translate }}</span>
              <span class="inventory-facts__value">
                {{ supplierReturn.totalValue !== null ? (supplierReturn.totalValue | number: '1.2-2') : '&mdash;' }}
              </span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'warehouseTransfers.detail.reference' | translate }}</span>
              <span class="inventory-facts__value">{{ supplierReturn.referenceNumber || '&mdash;' }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'quality.supplierReturns.completedAt' | translate }}</span>
              <span class="inventory-facts__value">
                {{ supplierReturn.completedAt ? (supplierReturn.completedAt | date: 'medium') : '&mdash;' }}
              </span>
            </div>
          </ng-container>

          <p-tabs value="lines">
            <p-tablist>
              <p-tab value="lines">
                {{ 'quality.supplierReturns.linesHeader' | translate }}
                <span class="inventory-tab-count">{{ supplierReturn.lines.length }}</span>
              </p-tab>
              <p-tab value="linkage">{{ 'quality.supplierReturns.linkageHeader' | translate }}</p-tab>
            </p-tablist>

            <p-tabpanels>
              <p-tabpanel value="lines">
                <gl-data-table [items]="supplierReturn.lines" [columns]="lineColumns()" [lazy]="false" [rowKey]="'id'">
                  <ng-template glCell="item" let-line>
                    <div class="inventory-identity">
                      <span class="inventory-identity__primary">{{ line.itemCode }}</span>
                      <span class="inventory-identity__secondary">{{ line.itemName | localizedName: line.itemArabicName }}</span>
                    </div>
                  </ng-template>
                </gl-data-table>
              </p-tabpanel>

              <p-tabpanel value="linkage">
                <dl class="inventory-facts inventory-facts--stacked">
                  <div class="inventory-facts__item">
                    <dt class="inventory-facts__label">{{ 'nav.goodsReceipts' | translate }}</dt>
                    <dd class="inventory-facts__value">
                      @if (supplierReturn.sourceGoodsReceiptId) {
                        <a [routerLink]="['/goods-receipts', supplierReturn.sourceGoodsReceiptId]">
                          {{ supplierReturn.sourceGoodsReceiptNumber }}
                        </a>
                      } @else {
                        &mdash;
                      }
                    </dd>
                  </div>
                  <div class="inventory-facts__item">
                    <dt class="inventory-facts__label">{{ 'goodsReceipts.list.purchaseOrder' | translate }}</dt>
                    <dd class="inventory-facts__value">
                      @if (supplierReturn.purchaseOrderId) {
                        <a [routerLink]="['/purchase-orders', supplierReturn.purchaseOrderId]">
                          {{ supplierReturn.purchaseOrderNumber }}
                        </a>
                      } @else {
                        &mdash;
                      }
                    </dd>
                  </div>
                  <div class="inventory-facts__item">
                    <dt class="inventory-facts__label">{{ 'nav.qualityInspections' | translate }}</dt>
                    <dd class="inventory-facts__value">{{ supplierReturn.qualityInspectionNumber || '&mdash;' }}</dd>
                  </div>
                  <div class="inventory-facts__item">
                    <dt class="inventory-facts__label">{{ 'common.notes' | translate }}</dt>
                    <dd class="inventory-facts__value">{{ supplierReturn.notes || '&mdash;' }}</dd>
                  </div>
                </dl>
              </p-tabpanel>
            </p-tabpanels>
          </p-tabs>
        </his-inventory-detail-page>
      } @else {
        <div class="inventory-empty">
          <p class="inventory-empty__title">{{ 'quality.supplierReturns.notFound' | translate }}</p>
          <a routerLink="/supplier-returns">{{ 'nav.supplierReturns' | translate }}</a>
        </div>
      }
    </his-inventory-page>
  `,
  styleUrl: './supplier-return-detail.page.scss',
})
export class SupplierReturnDetailPage {
  private readonly supplierReturnService = inject(SupplierReturnService);
  private readonly route = inject(ActivatedRoute);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);
  private readonly decimalPipe = inject(DecimalPipe);
  protected readonly permissionService = inject(PermissionService);

  protected readonly supplierReturn = signal<SupplierReturn | null>(null);
  protected readonly loading = signal(true);
  protected readonly completing = signal(false);
  protected readonly cancelling = signal(false);

  constructor() {
    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.load(id);
    } else {
      this.loading.set(false);
    }
  }

  /**
   * A supplier return is only open while it is a Draft; once completed or cancelled the stock has
   * already moved and there is nothing left to do here. Complete and Cancel used to sit side by
   * side as equal-weight buttons, one of them irreversible.
   */
  protected readonly actions = computed<RecordActions>(() => {
    const supplierReturn = this.supplierReturn();

    if (!supplierReturn || supplierReturn.status !== 'Draft') {
      return { primary: null, overflow: [] };
    }

    if (!this.permissionService.hasPermission('inventory:supplier-returns:write')) {
      return { primary: null, overflow: [] };
    }

    return {
      primary: {
        labelKey: 'quality.supplierReturns.complete',
        busy: this.completing(),
        run: () => this.complete(supplierReturn),
      },
      overflow: [
        {
          label: this.translate.instant('common.cancel'),
          icon: 'pi pi-times',
          styleClass: 'inventory-menu-item--danger',
          command: () => this.cancel(supplierReturn),
        },
      ],
    };
  });

  protected severity(status: SupplierReturnStatus): TagSeverity {
    return STATUS_SEVERITY[status];
  }

  protected readonly lineColumns = computed<DataTableColumn<SupplierReturnLine>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'item', header: this.translate.instant('common.item'), alwaysVisible: true },
      { key: 'quantity', header: this.translate.instant('common.quantity'), cell: (row) => this.decimalPipe.transform(row.quantity, '1.0-4') ?? '' },
      { key: 'fromStatus', header: this.translate.instant('quality.supplierReturns.fromStatus'), cell: (row) => this.translate.instant('stockStatus.' + row.fromStatus) },
      { key: 'lotNumber', header: this.translate.instant('expiringStock.lotNumber'), cell: (row) => row.lotNumber || '—' },
      {
        key: 'unitCost',
        header: this.translate.instant('stockValuation.unitCost'),
        cell: (row) => (row.unitCost !== null ? (this.decimalPipe.transform(row.unitCost, '1.2-2') ?? '') : '—'),
      },
      { key: 'conditionNote', header: this.translate.instant('quality.supplierReturns.condition'), cell: (row) => row.conditionNote || '—' },
    ];
  });

  protected async complete(supplierReturn: SupplierReturn): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('quality.supplierReturns.completeConfirmTitle'),
      message: this.translate.instant('quality.supplierReturns.completeConfirmMessage'),
      confirmLabel: this.translate.instant('quality.supplierReturns.complete'),
    });

    if (!confirmed) {
      return;
    }

    this.completing.set(true);

    this.supplierReturnService.complete(supplierReturn.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('quality.supplierReturns.completedToast'));
        this.completing.set(false);
        this.load(supplierReturn.id);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('quality.supplierReturns.completeError'));
        this.completing.set(false);
      },
    });
  }

  protected async cancel(supplierReturn: SupplierReturn): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('quality.supplierReturns.cancelConfirmTitle'),
      message: this.translate.instant('quality.supplierReturns.cancelConfirmMessage'),
      confirmLabel: this.translate.instant('common.cancel'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.cancelling.set(true);

    this.supplierReturnService.cancel(supplierReturn.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('quality.supplierReturns.cancelledToast'));
        this.cancelling.set(false);
        this.load(supplierReturn.id);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('quality.supplierReturns.cancelError'));
        this.cancelling.set(false);
      },
    });
  }

  private load(id: string): void {
    this.loading.set(true);

    this.supplierReturnService.getById(id).subscribe({
      next: (supplierReturn) => {
        this.supplierReturn.set(supplierReturn);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('quality.supplierReturns.loadError'));
        this.supplierReturn.set(null);
        this.loading.set(false);
      },
    });
  }
}
