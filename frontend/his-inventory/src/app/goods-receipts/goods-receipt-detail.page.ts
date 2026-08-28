import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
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
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import {
  GoodsReceipt,
  GoodsReceiptStatus,
  RECEIPT_DISCREPANCY_RESOLUTIONS,
  ReceiptDiscrepancy,
  ReceiptDiscrepancyResolution,
} from '../purchase-orders/goods-receipt.models';
import { GoodsReceiptService } from '../purchase-orders/goods-receipt.service';

type TagSeverity = 'success' | 'info' | 'warn' | 'danger' | 'secondary';

/**
 * A receipt is not usable stock the moment it is booked: it lands in PendingInspection and is
 * released by quality inspection. This page is where that state, the batches behind it, and any
 * unresolved delivery problems are visible in one place.
 */
const STATUS_SEVERITY: Record<GoodsReceiptStatus, TagSeverity> = {
  Posted: 'info',
  Voided: 'danger',
  PendingInspection: 'warn',
  PartiallyInspected: 'warn',
  Inspected: 'success',
};

@Component({
  selector: 'his-inventory-goods-receipt-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ReactiveFormsModule,
    RouterLink,
    InventoryNavComponent,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    CardModule,
    DialogModule,
    InputTextModule,
    MessageModule,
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

      <div class="goods-receipt-detail">
        @if (loading()) {
          <p>{{ 'common.loading' | translate }}</p>
        } @else if (receipt(); as receipt) {
          <header class="goods-receipt-detail__header">
            <div>
              <a routerLink="/goods-receipts" class="goods-receipt-detail__back">{{ 'nav.goodsReceipts' | translate }}</a>
              <h1>{{ receipt.number }}</h1>
              <p class="goods-receipt-detail__subtitle">
                <a [routerLink]="['/purchase-orders', receipt.purchaseOrderId]">{{ receipt.purchaseOrderNumber }}</a>
                &middot; {{ receipt.supplierName | localizedName: receipt.supplierArabicName }}
              </p>
            </div>

            <div class="goods-receipt-detail__header-actions">
              <p-tag [severity]="severity(receipt.status)" [value]="'goodsReceipts.status.' + receipt.status | translate" />

              @if (canVoid(receipt) && permissionService.hasPermission('inventory:goods-receipts:write')) {
                <p-button
                  severity="danger"
                  [outlined]="true"
                  [loading]="voiding()"
                  [label]="'warehouseTransfers.list.void' | translate"
                  (onClick)="voidReceipt(receipt)"
                />
              }
            </div>
          </header>

          @if (receipt.status !== 'Voided' && receipt.status !== 'Inspected') {
            <p-message severity="warn" [closable]="false">
              {{ 'goodsReceipts.detail.pendingInspectionNotice' | translate }}
            </p-message>
          }

          @if (receipt.hasOpenDiscrepancies) {
            <p-message severity="error" [closable]="false">
              {{ 'goodsReceipts.detail.openDiscrepanciesNotice' | translate }}
            </p-message>
          }

          <div class="goods-receipt-detail__grid">
            <p-card [header]="'goodsReceipts.detail.deliveryHeader' | translate">
              <dl class="goods-receipt-detail__meta">
                <dt>{{ 'common.warehouse' | translate }}</dt>
                <dd>{{ receipt.warehouseName | localizedName: receipt.warehouseArabicName }}</dd>

                <dt>{{ 'goodsReceipts.list.receivedAt' | translate }}</dt>
                <dd>{{ receipt.receivedAt | date: 'medium' }}</dd>

                <dt>{{ 'goodsReceipts.detail.receivedBy' | translate }}</dt>
                <dd>{{ receipt.receivedByUserName || '—' }}</dd>

                <dt>{{ 'warehouseTransfers.detail.reference' | translate }}</dt>
                <dd>{{ receipt.referenceNumber || '—' }}</dd>

                <dt>{{ 'goodsReceipts.form.deliveryNoteNumber' | translate }}</dt>
                <dd>{{ receipt.deliveryNoteNumber || '—' }}</dd>

                <dt>{{ 'goodsReceipts.form.invoiceReference' | translate }}</dt>
                <dd>{{ receipt.invoiceReference || '—' }}</dd>

                <dt>{{ 'goodsReceipts.detail.receivingLocation' | translate }}</dt>
                <dd>{{ receipt.receivingLocationName || '—' }}</dd>

                <dt>{{ 'goodsReceipts.detail.totalReceived' | translate }}</dt>
                <dd>{{ receipt.totalReceivedQuantity | number: '1.0-4' }}</dd>
              </dl>
            </p-card>

            <p-card [header]="'goodsReceipts.detail.conditionHeader' | translate">
              <dl class="goods-receipt-detail__meta">
                <dt>{{ 'goodsReceipts.form.packageCondition' | translate }}</dt>
                <dd>{{ 'goodsReceipts.packageCondition.' + receipt.packageCondition | translate }}</dd>

                <dt>{{ 'goodsReceipts.form.packageConditionNote' | translate }}</dt>
                <dd>{{ receipt.packageConditionNote || '—' }}</dd>

                <dt>{{ 'goodsReceipts.form.recordedTemperature' | translate }}</dt>
                <dd>
                  @if (receipt.recordedTemperatureCelsius !== null) {
                    {{ receipt.recordedTemperatureCelsius | number: '1.1-2' }} &deg;C
                  } @else {
                    —
                  }
                </dd>

                <dt>{{ 'goodsReceipts.form.coldChainIntact' | translate }}</dt>
                <dd>
                  @if (receipt.coldChainIntact === null) {
                    —
                  } @else {
                    {{ (receipt.coldChainIntact ? 'common.yes' : 'common.no') | translate }}
                  }
                </dd>

                <dt>{{ 'common.notes' | translate }}</dt>
                <dd>{{ receipt.notes || '—' }}</dd>
              </dl>
            </p-card>
          </div>

          <p-card [header]="'goodsReceipts.detail.batchesHeader' | translate">
            <p-table [value]="receipt.lines" dataKey="id" styleClass="inventory-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.item' | translate }}</th>
                  <th>{{ 'goodsReceipts.list.receivedQty' | translate }}</th>
                  <th>{{ 'goodsReceipts.list.bonus' | translate }}</th>
                  <th>{{ 'stockValuation.unitCost' | translate }}</th>
                  <th>{{ 'expiringStock.lotNumber' | translate }}</th>
                  <th>{{ 'expiringStock.expiryDate' | translate }}</th>
                  <th>{{ 'goodsReceipts.form.manufacturingDate' | translate }}</th>
                  <th>{{ 'goodsReceipts.form.countryOfOrigin' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-line>
                <tr>
                  <td>{{ line.itemCode }} — {{ line.itemName | localizedName: line.itemArabicName }}</td>
                  <td>{{ line.quantity | number: '1.0-4' }}</td>
                  <td>{{ line.bonusQuantity !== null ? (line.bonusQuantity | number: '1.0-4') : '—' }}</td>
                  <td>{{ line.unitCost !== null ? (line.unitCost | number: '1.2-2') : '—' }}</td>
                  <td>{{ line.lotNumber || '—' }}</td>
                  <td>{{ line.expiryDate || '—' }}</td>
                  <td>{{ line.manufacturingDate || '—' }}</td>
                  <td>{{ line.countryOfOrigin || '—' }}</td>
                  <td>{{ 'stockStatus.' + line.receivedIntoStatus | translate }}</td>
                </tr>
              </ng-template>
            </p-table>
          </p-card>

          <p-card [header]="'goodsReceipts.form.discrepancies' | translate">
            @if (receipt.discrepancies.length === 0) {
              <div class="inventory-empty">
                <p class="inventory-empty__title">{{ 'goodsReceipts.detail.noDiscrepancies' | translate }}</p>
              </div>
            } @else {
              <p-table [value]="receipt.discrepancies" dataKey="id" styleClass="inventory-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'goodsReceipts.form.discrepancyType' | translate }}</th>
                    <th>{{ 'common.item' | translate }}</th>
                    <th>{{ 'common.description' | translate }}</th>
                    <th>{{ 'goodsReceipts.form.expectedQuantity' | translate }}</th>
                    <th>{{ 'goodsReceipts.form.actualQuantity' | translate }}</th>
                    <th>{{ 'goodsReceipts.form.damagedQuantity' | translate }}</th>
                    <th>{{ 'goodsReceipts.detail.resolution' | translate }}</th>
                    <th></th>
                  </tr>
                </ng-template>
                <ng-template #body let-discrepancy>
                  <tr>
                    <td>{{ 'goodsReceipts.discrepancyType.' + discrepancy.type | translate }}</td>
                    <td>{{ discrepancy.itemCode || '—' }}</td>
                    <td>{{ discrepancy.description }}</td>
                    <td>{{ discrepancy.expectedQuantity !== null ? (discrepancy.expectedQuantity | number: '1.0-4') : '—' }}</td>
                    <td>{{ discrepancy.actualQuantity !== null ? (discrepancy.actualQuantity | number: '1.0-4') : '—' }}</td>
                    <td>{{ discrepancy.damagedQuantity !== null ? (discrepancy.damagedQuantity | number: '1.0-4') : '—' }}</td>
                    <td>
                      <p-tag
                        [severity]="discrepancy.resolution === 'Pending' ? 'warn' : 'success'"
                        [value]="'goodsReceipts.discrepancyResolution.' + discrepancy.resolution | translate"
                      />
                      @if (discrepancy.resolutionNote) {
                        <div class="goods-receipt-detail__resolution-note">{{ discrepancy.resolutionNote }}</div>
                      }
                    </td>
                    <td>
                      @if (discrepancy.resolution === 'Pending' && permissionService.hasPermission('inventory:goods-receipts:write')) {
                        <p-button
                          severity="secondary"
                          [text]="true"
                          [label]="'goodsReceipts.detail.resolve' | translate"
                          (onClick)="openResolveDialog(discrepancy)"
                        />
                      }
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            }
          </p-card>
        } @else {
          <p>{{ 'goodsReceipts.detail.notFound' | translate }}</p>
        }
      </div>

      <p-dialog
        [visible]="!!resolvingDiscrepancy()"
        (visibleChange)="onResolveDialogVisibleChange($event)"
        [modal]="true"
        [style]="{ width: '32rem' }"
        [header]="'goodsReceipts.detail.resolveDialogTitle' | translate"
      >
        <form [formGroup]="resolveForm" (ngSubmit)="submitResolution()" class="goods-receipt-detail__resolve-form">
          <label class="goods-receipt-detail__field" for="grn-resolution">
            {{ 'goodsReceipts.detail.resolution' | translate }}
            <p-select
              inputId="grn-resolution"
              formControlName="resolution"
              [options]="resolutionOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="goods-receipt-detail__field" for="grn-resolution-note">
            {{ 'goodsReceipts.detail.resolutionNote' | translate }}
            <input id="grn-resolution-note" pInputText formControlName="resolutionNote" />
          </label>

          <div class="goods-receipt-detail__dialog-actions">
            <p-button
              type="button"
              severity="secondary"
              [text]="true"
              [label]="'common.cancel' | translate"
              (onClick)="closeResolveDialog()"
            />
            <p-button type="submit" [loading]="resolving()" [label]="'goodsReceipts.detail.resolve' | translate" />
          </div>
        </form>
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './goods-receipt-detail.page.scss',
})
export class GoodsReceiptDetailPage {
  private readonly goodsReceiptService = inject(GoodsReceiptService);
  private readonly route = inject(ActivatedRoute);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly permissionService = inject(PermissionService);

  protected readonly receipt = signal<GoodsReceipt | null>(null);
  protected readonly loading = signal(true);
  protected readonly voiding = signal(false);
  protected readonly resolving = signal(false);
  protected readonly resolvingDiscrepancy = signal<ReceiptDiscrepancy | null>(null);

  protected readonly resolveForm = this.formBuilder.nonNullable.group({
    resolution: ['AcceptedAsIs' as ReceiptDiscrepancyResolution],
    resolutionNote: [''],
  });

  protected readonly resolutionOptions = computed(() =>
    RECEIPT_DISCREPANCY_RESOLUTIONS.map((value) => ({
      value,
      label: this.translate.instant(`goodsReceipts.discrepancyResolution.${value}`),
    })),
  );

  constructor() {
    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.load(id);
    } else {
      this.loading.set(false);
    }
  }

  protected severity(status: GoodsReceiptStatus): TagSeverity {
    return STATUS_SEVERITY[status];
  }

  /** Inspected stock is already in circulation, so it is corrected by adjustment, not by voiding. */
  protected canVoid(receipt: GoodsReceipt): boolean {
    return receipt.status !== 'Voided' && receipt.status !== 'Inspected';
  }

  protected openResolveDialog(discrepancy: ReceiptDiscrepancy): void {
    this.resolveForm.reset({ resolution: 'AcceptedAsIs', resolutionNote: '' });
    this.resolvingDiscrepancy.set(discrepancy);
  }

  protected closeResolveDialog(): void {
    this.resolvingDiscrepancy.set(null);
  }

  protected onResolveDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeResolveDialog();
    }
  }

  protected submitResolution(): void {
    const receipt = this.receipt();
    const discrepancy = this.resolvingDiscrepancy();

    if (!receipt || !discrepancy) {
      return;
    }

    const value = this.resolveForm.getRawValue();
    this.resolving.set(true);

    this.goodsReceiptService
      .resolveDiscrepancy(
        receipt.id,
        discrepancy.id,
        { resolution: value.resolution, resolutionNote: value.resolutionNote || null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('goodsReceipts.detail.resolvedToast'));
          this.resolving.set(false);
          this.closeResolveDialog();
          this.load(receipt.id);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('goodsReceipts.detail.resolveError'));
          this.resolving.set(false);
        },
      });
  }

  protected async voidReceipt(receipt: GoodsReceipt): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('goodsReceipts.list.voidConfirmTitle'),
      message: this.translate.instant('goodsReceipts.list.voidConfirmMessage'),
      confirmLabel: this.translate.instant('goodsReceipts.list.voidConfirmLabel'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.voiding.set(true);

    this.goodsReceiptService.void(receipt.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('goodsReceipts.list.voidedToast'));
        this.voiding.set(false);
        this.load(receipt.id);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('goodsReceipts.list.voidError'));
        this.voiding.set(false);
      },
    });
  }

  private load(id: string): void {
    this.loading.set(true);

    this.goodsReceiptService.getById(id).subscribe({
      next: (receipt) => {
        this.receipt.set(receipt);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('goodsReceipts.detail.loadError'));
        this.receipt.set(null);
        this.loading.set(false);
      },
    });
  }
}
