import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {
  AppShellLayoutComponent,
  ConfirmDialogService,
  LocalizedNamePipe,
  PermissionService,
  ToastService,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { SupplierReturn, SupplierReturnStatus } from './quality.models';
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
    AppShellLayoutComponent,
    RouterLink,
    InventoryNavComponent,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    CardModule,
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

      <div class="supplier-return-detail">
        @if (loading()) {
          <p>{{ 'common.loading' | translate }}</p>
        } @else if (supplierReturn(); as supplierReturn) {
          <header class="supplier-return-detail__header">
            <div>
              <a routerLink="/supplier-returns" class="supplier-return-detail__back">{{ 'nav.supplierReturns' | translate }}</a>
              <h1>{{ supplierReturn.number }}</h1>
              <p class="supplier-return-detail__subtitle">
                {{ supplierReturn.supplierName | localizedName: supplierReturn.supplierArabicName }}
                &middot; {{ 'quality.returnReason.' + supplierReturn.reason | translate }}
              </p>
            </div>

            <div class="supplier-return-detail__header-actions">
              <p-tag
                [severity]="severity(supplierReturn.status)"
                [value]="'quality.returnStatus.' + supplierReturn.status | translate"
              />

              @if (supplierReturn.status === 'Draft' && permissionService.hasPermission('inventory:supplier-returns:write')) {
                <p-button
                  [loading]="completing()"
                  [label]="'quality.supplierReturns.complete' | translate"
                  (onClick)="complete(supplierReturn)"
                />
                <p-button
                  severity="danger"
                  [outlined]="true"
                  [loading]="cancelling()"
                  [label]="'common.cancel' | translate"
                  (onClick)="cancel(supplierReturn)"
                />
              }
            </div>
          </header>

          <div class="supplier-return-detail__grid">
            <p-card [header]="'quality.supplierReturns.detailsHeader' | translate">
              <dl class="supplier-return-detail__meta">
                <dt>{{ 'common.warehouse' | translate }}</dt>
                <dd>{{ supplierReturn.warehouseName | localizedName: supplierReturn.warehouseArabicName }}</dd>

                <dt>{{ 'warehouseTransfers.detail.reference' | translate }}</dt>
                <dd>{{ supplierReturn.referenceNumber || '—' }}</dd>

                <dt>{{ 'quality.supplierReturns.completedAt' | translate }}</dt>
                <dd>{{ supplierReturn.completedAt ? (supplierReturn.completedAt | date: 'medium') : '—' }}</dd>

                <dt>{{ 'common.quantity' | translate }}</dt>
                <dd>{{ supplierReturn.totalQuantity | number: '1.0-4' }}</dd>

                <dt>{{ 'quality.supplierReturns.totalValue' | translate }}</dt>
                <dd>{{ supplierReturn.totalValue !== null ? (supplierReturn.totalValue | number: '1.2-2') : '—' }}</dd>

                <dt>{{ 'common.notes' | translate }}</dt>
                <dd>{{ supplierReturn.notes || '—' }}</dd>
              </dl>
            </p-card>

            <p-card [header]="'quality.supplierReturns.linkageHeader' | translate">
              <dl class="supplier-return-detail__meta">
                <dt>{{ 'nav.goodsReceipts' | translate }}</dt>
                <dd>
                  @if (supplierReturn.sourceGoodsReceiptId) {
                    <a [routerLink]="['/goods-receipts', supplierReturn.sourceGoodsReceiptId]">
                      {{ supplierReturn.sourceGoodsReceiptNumber }}
                    </a>
                  } @else {
                    —
                  }
                </dd>

                <dt>{{ 'goodsReceipts.list.purchaseOrder' | translate }}</dt>
                <dd>
                  @if (supplierReturn.purchaseOrderId) {
                    <a [routerLink]="['/purchase-orders', supplierReturn.purchaseOrderId]">
                      {{ supplierReturn.purchaseOrderNumber }}
                    </a>
                  } @else {
                    —
                  }
                </dd>

                <dt>{{ 'nav.qualityInspections' | translate }}</dt>
                <dd>{{ supplierReturn.qualityInspectionNumber || '—' }}</dd>
              </dl>
            </p-card>
          </div>

          <p-card [header]="'quality.supplierReturns.linesHeader' | translate">
            <p-table [value]="supplierReturn.lines" dataKey="id" styleClass="inventory-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.item' | translate }}</th>
                  <th>{{ 'common.quantity' | translate }}</th>
                  <th>{{ 'quality.supplierReturns.fromStatus' | translate }}</th>
                  <th>{{ 'expiringStock.lotNumber' | translate }}</th>
                  <th>{{ 'stockValuation.unitCost' | translate }}</th>
                  <th>{{ 'quality.supplierReturns.condition' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-line>
                <tr>
                  <td>{{ line.itemCode }} — {{ line.itemName | localizedName: line.itemArabicName }}</td>
                  <td>{{ line.quantity | number: '1.0-4' }}</td>
                  <td>{{ 'stockStatus.' + line.fromStatus | translate }}</td>
                  <td>{{ line.lotNumber || '—' }}</td>
                  <td>{{ line.unitCost !== null ? (line.unitCost | number: '1.2-2') : '—' }}</td>
                  <td>{{ line.conditionNote || '—' }}</td>
                </tr>
              </ng-template>
            </p-table>
          </p-card>
        } @else {
          <p>{{ 'quality.supplierReturns.notFound' | translate }}</p>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './supplier-return-detail.page.scss',
})
export class SupplierReturnDetailPage {
  private readonly supplierReturnService = inject(SupplierReturnService);
  private readonly route = inject(ActivatedRoute);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);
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

  protected severity(status: SupplierReturnStatus): TagSeverity {
    return STATUS_SEVERITY[status];
  }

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
