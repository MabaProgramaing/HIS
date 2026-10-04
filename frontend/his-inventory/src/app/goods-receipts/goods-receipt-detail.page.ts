import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import {ConfirmDialogService, LocalizedNamePipe, PermissionService, ToastService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { SkeletonModule } from 'primeng/skeleton';
import { TabsModule } from 'primeng/tabs';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryDetailPageComponent } from '../shared/inventory-detail-page.component';
import {
  GoodsReceipt,
  GoodsReceiptStatus,
  RECEIPT_DISCREPANCY_RESOLUTIONS,
  ReceiptDiscrepancy,
  ReceiptDiscrepancyResolution,
} from '../purchase-orders/goods-receipt.models';
import { GoodsReceiptService } from '../purchase-orders/goods-receipt.service';
import { PharmaceuticalAcceptanceService, ReceiptPharmaceuticalAcceptance } from './pharmaceutical-acceptance.service';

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
    ReactiveFormsModule,
    RouterLink,
    InventoryPageComponent,
    InventoryFormDialogComponent,
    InventoryDetailPageComponent,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    SkeletonModule,
    TabsModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    TableModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <his-inventory-page bare>
      @if (loading()) {
        <div class="inventory-skeleton" aria-busy="true">
          <p-skeleton height="2rem" width="18rem" />
          <p-skeleton height="4rem" />
          <p-skeleton height="20rem" />
        </div>
      } @else if (receipt(); as receipt) {
        <his-inventory-detail-page
          [title]="receipt.number"
          backLink="/goods-receipts"
          [backLabel]="'nav.goodsReceipts' | translate"
        >
          <span detail-subtitle>
            <a [routerLink]="['/purchase-orders', receipt.purchaseOrderId]">{{ receipt.purchaseOrderNumber }}</a>
            &middot; {{ receipt.supplierName | localizedName: receipt.supplierArabicName }}
          </span>

          <p-tag
            detail-status
            [severity]="severity(receipt.status)"
            [value]="'goodsReceipts.status.' + receipt.status | translate"
          />

          <!-- Void is the only lifecycle action a receipt has, and it is destructive, so it is the
               outlined secondary rather than a filled primary: nothing here is a "next step" the
               receiving clerk is expected to take. -->
          <div detail-actions>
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

          <!-- The six facts a receiving clerk actually checks against the paperwork in their hand.
               The other twelve were equal-weight rows in two card-wrapped definition lists that
               together outweighed the batch table they were describing; they live in Condition now. -->
          <ng-container detail-facts>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'common.warehouse' | translate }}</span>
              <span class="inventory-facts__value">{{ receipt.warehouseName | localizedName: receipt.warehouseArabicName }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'goodsReceipts.list.receivedAt' | translate }}</span>
              <span class="inventory-facts__value">{{ receipt.receivedAt | date: 'medium' }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'goodsReceipts.detail.receivedBy' | translate }}</span>
              <span class="inventory-facts__value">{{ receipt.receivedByUserName || '&mdash;' }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'goodsReceipts.form.deliveryNoteNumber' | translate }}</span>
              <span class="inventory-facts__value">{{ receipt.deliveryNoteNumber || '&mdash;' }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'goodsReceipts.detail.totalReceived' | translate }}</span>
              <span class="inventory-facts__value">{{ receipt.totalReceivedQuantity | number: '1.0-4' }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'goodsReceipts.form.packageCondition' | translate }}</span>
              <span class="inventory-facts__value">{{ 'goodsReceipts.packageCondition.' + receipt.packageCondition | translate }}</span>
            </div>
          </ng-container>

          <ng-container detail-banners>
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
          </ng-container>

          <!-- Batches first: it is what the page is for. Discrepancies carries a count because an
               unresolved one blocks inspection, and it was previously a card you had to scroll to
               before discovering it was empty. -->
          <p-tabs value="batches">
            <p-tablist>
              <p-tab value="batches">{{ 'goodsReceipts.detail.batchesHeader' | translate }}</p-tab>
              <p-tab value="discrepancies">
                {{ 'goodsReceipts.form.discrepancies' | translate }}
                @if (receipt.discrepancies.length) {
                  <span class="inventory-tab-count">{{ receipt.discrepancies.length }}</span>
                }
              </p-tab>
              <p-tab value="pharmaceutical-acceptance">
                {{ 'goodsReceipts.detail.pharmaceuticalAcceptance' | translate }}
                @if (pendingAcceptanceCount() > 0) {
                  <p-tag severity="warn" [value]="pendingAcceptanceCount().toString()" />
                }
              </p-tab>
              <p-tab value="condition">{{ 'goodsReceipts.detail.conditionHeader' | translate }}</p-tab>
            </p-tablist>

            <p-tabpanels>
              <p-tabpanel value="batches">
                <p-table [value]="receipt.lines" dataKey="id" styleClass="inventory-table">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'common.item' | translate }}</th>
                      <th class="inventory-numeric">{{ 'goodsReceipts.list.receivedQty' | translate }}</th>
                      <th class="inventory-numeric">{{ 'goodsReceipts.list.bonus' | translate }}</th>
                      <th class="inventory-numeric">{{ 'stockValuation.unitCost' | translate }}</th>
                      <th class="inventory-numeric">{{ 'goodsReceipts.detail.landedUnitCost' | translate }}</th>
                      <th>{{ 'expiringStock.lotNumber' | translate }}</th>
                      <th>{{ 'expiringStock.expiryDate' | translate }}</th>
                      <th>{{ 'common.status' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-line>
                    <tr>
                      <td>
                        <div class="inventory-identity">
                          <span class="inventory-identity__primary">{{ line.itemCode }}</span>
                          <span class="inventory-identity__secondary">{{ line.itemName | localizedName: line.itemArabicName }}</span>
                        </div>
                      </td>
                      <td class="inventory-numeric">{{ line.quantity | number: '1.0-4' }}</td>
                      <td class="inventory-numeric">{{ line.bonusQuantity !== null ? (line.bonusQuantity | number: '1.0-4') : '&mdash;' }}</td>
                      <td class="inventory-numeric">{{ line.unitCost !== null ? (line.unitCost | number: '1.2-2') : '&mdash;' }}</td>
                      <td class="inventory-numeric">{{ line.landedCostPerUnit > 0 && line.landedUnitCost !== null ? (line.landedUnitCost | number: '1.2-4') : '&mdash;' }}</td>
                      <td class="inventory-identifier">{{ line.lotNumber || '&mdash;' }}</td>
                      <td>{{ line.expiryDate || '&mdash;' }}</td>
                      <td>{{ 'stockStatus.' + line.receivedIntoStatus | translate }}</td>
                    </tr>
                  </ng-template>
                </p-table>
              </p-tabpanel>

              <p-tabpanel value="discrepancies">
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
                        <th class="inventory-numeric">{{ 'goodsReceipts.form.expectedQuantity' | translate }}</th>
                        <th class="inventory-numeric">{{ 'goodsReceipts.form.actualQuantity' | translate }}</th>
                        <th class="inventory-numeric">{{ 'goodsReceipts.form.damagedQuantity' | translate }}</th>
                        <th>{{ 'goodsReceipts.detail.resolution' | translate }}</th>
                        <th></th>
                      </tr>
                    </ng-template>
                    <ng-template #body let-discrepancy>
                      <tr>
                        <td>{{ 'goodsReceipts.discrepancyType.' + discrepancy.type | translate }}</td>
                        <td>{{ discrepancy.itemCode || '&mdash;' }}</td>
                        <td>{{ discrepancy.description }}</td>
                        <td class="inventory-numeric">{{ discrepancy.expectedQuantity !== null ? (discrepancy.expectedQuantity | number: '1.0-4') : '&mdash;' }}</td>
                        <td class="inventory-numeric">{{ discrepancy.actualQuantity !== null ? (discrepancy.actualQuantity | number: '1.0-4') : '&mdash;' }}</td>
                        <td class="inventory-numeric">{{ discrepancy.damagedQuantity !== null ? (discrepancy.damagedQuantity | number: '1.0-4') : '&mdash;' }}</td>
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
              </p-tabpanel>

              <p-tabpanel value="pharmaceutical-acceptance">
                @if (acceptances().length === 0) {
                  <div class="inventory-empty">
                    <p class="inventory-empty__title">{{ 'goodsReceipts.detail.noPharmaceuticalAcceptance' | translate }}</p>
                  </div>
                } @else {
                  <p-table [value]="acceptances()" dataKey="id" styleClass="inventory-table">
                    <ng-template #header>
                      <tr>
                        <th>{{ 'common.item' | translate }}</th>
                        <th>{{ 'goodsReceipts.form.lotNumber' | translate }}</th>
                        <th class="inventory-numeric">{{ 'common.quantity' | translate }}</th>
                        <th>{{ 'common.status' | translate }}</th>
                        <th>{{ 'goodsReceipts.detail.decidedBy' | translate }}</th>
                      </tr>
                    </ng-template>
                    <ng-template #body let-acceptance>
                      <tr>
                        <td>
                          {{ acceptance.medicationGenericName }}
                          <div class="goods-receipt-detail__resolution-note">{{ acceptance.itemCode }}</div>
                        </td>
                        <td>{{ acceptance.lotNumber || '&mdash;' }}</td>
                        <td class="inventory-numeric">{{ acceptance.receivedQuantity | number: '1.0-4' }}</td>
                        <td>
                          <p-tag
                            [severity]="acceptance.outcome === 'Accepted' ? 'success' : acceptance.outcome === 'Rejected' ? 'danger' : 'warn'"
                            [value]="'goodsReceipts.pharmaceuticalAcceptance.' + acceptance.outcome | translate"
                          />
                          @if (acceptance.rejectionReasonName) {
                            <div class="goods-receipt-detail__resolution-note">{{ acceptance.rejectionReasonName }}</div>
                          }
                        </td>
                        <td>
                          {{ acceptance.decidedByName || '&mdash;' }}
                          @if (acceptance.decidedAt) {
                            <div class="goods-receipt-detail__resolution-note">{{ acceptance.decidedAt | date: 'short' }}</div>
                          }
                        </td>
                      </tr>
                    </ng-template>
                  </p-table>
                  <p class="goods-receipt-detail__resolution-note">
                    {{ 'goodsReceipts.detail.pharmaceuticalAcceptanceHint' | translate }}
                  </p>
                }
              </p-tabpanel>

              <p-tabpanel value="condition">
                <dl class="inventory-facts inventory-facts--stacked">
                  <div class="inventory-facts__item">
                    <dt class="inventory-facts__label">{{ 'warehouseTransfers.detail.reference' | translate }}</dt>
                    <dd class="inventory-facts__value">{{ receipt.referenceNumber || '&mdash;' }}</dd>
                  </div>
                  <div class="inventory-facts__item">
                    <dt class="inventory-facts__label">{{ 'goodsReceipts.form.invoiceReference' | translate }}</dt>
                    <dd class="inventory-facts__value">{{ receipt.invoiceReference || '&mdash;' }}</dd>
                  </div>
                  <div class="inventory-facts__item">
                    <dt class="inventory-facts__label">{{ 'goodsReceipts.detail.receivingLocation' | translate }}</dt>
                    <dd class="inventory-facts__value">{{ receipt.receivingLocationName || '&mdash;' }}</dd>
                  </div>
                  <div class="inventory-facts__item">
                    <dt class="inventory-facts__label">{{ 'goodsReceipts.form.packageConditionNote' | translate }}</dt>
                    <dd class="inventory-facts__value">{{ receipt.packageConditionNote || '&mdash;' }}</dd>
                  </div>
                  <div class="inventory-facts__item">
                    <dt class="inventory-facts__label">{{ 'goodsReceipts.form.recordedTemperature' | translate }}</dt>
                    <dd class="inventory-facts__value">
                      @if (receipt.recordedTemperatureCelsius !== null) {
                        {{ receipt.recordedTemperatureCelsius | number: '1.1-2' }} &deg;C
                      } @else {
                        &mdash;
                      }
                    </dd>
                  </div>
                  <div class="inventory-facts__item">
                    <dt class="inventory-facts__label">{{ 'goodsReceipts.form.coldChainIntact' | translate }}</dt>
                    <dd class="inventory-facts__value">
                      @if (receipt.coldChainIntact === null) {
                        &mdash;
                      } @else {
                        {{ (receipt.coldChainIntact ? 'common.yes' : 'common.no') | translate }}
                      }
                    </dd>
                  </div>
                  <div class="inventory-facts__item">
                    <dt class="inventory-facts__label">{{ 'common.notes' | translate }}</dt>
                    <dd class="inventory-facts__value">{{ receipt.notes || '&mdash;' }}</dd>
                  </div>
                </dl>
              </p-tabpanel>
            </p-tabpanels>
          </p-tabs>
        </his-inventory-detail-page>
      } @else {
        <div class="inventory-empty">
          <p class="inventory-empty__title">{{ 'goodsReceipts.detail.notFound' | translate }}</p>
          <a routerLink="/goods-receipts">{{ 'nav.goodsReceipts' | translate }}</a>
        </div>
      }

      <his-inventory-form-dialog
        [visible]="!!resolvingDiscrepancy()"
        (visibleChange)="onResolveDialogVisibleChange($event)"
        [header]="'goodsReceipts.detail.resolveDialogTitle' | translate"
        [saving]="resolving()"
        [submitLabel]="'goodsReceipts.detail.resolve' | translate"
        (submitted)="submitResolution()"
        (cancelled)="closeResolveDialog()"
      >
        <div [formGroup]="resolveForm" class="goods-receipt-detail__resolve-form">
          <label class="inventory-field" for="grn-resolution">
            {{ 'goodsReceipts.detail.resolution' | translate }}
            <p-select
              inputId="grn-resolution"
              formControlName="resolution"
              [options]="resolutionOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="inventory-field" for="grn-resolution-note">
            {{ 'goodsReceipts.detail.resolutionNote' | translate }}
            <input id="grn-resolution-note" pInputText formControlName="resolutionNote" />
          </label>
        </div>
      </his-inventory-form-dialog>
    </his-inventory-page>
  `,
  styleUrl: './goods-receipt-detail.page.scss',
})
export class GoodsReceiptDetailPage {
  private readonly goodsReceiptService = inject(GoodsReceiptService);
  private readonly acceptanceService = inject(PharmaceuticalAcceptanceService);
  private readonly route = inject(ActivatedRoute);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly permissionService = inject(PermissionService);

  protected readonly receipt = signal<GoodsReceipt | null>(null);

  /** What the pharmacy has yet to accept on this receipt (HIS-077); read-only here. */
  protected readonly acceptances = signal<ReceiptPharmaceuticalAcceptance[]>([]);

  protected readonly pendingAcceptanceCount = computed(() => this.acceptances().filter((a) => a.outcome === 'Pending').length);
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

  /**
   * An inspected receipt can be voided too: the backend checks that every unit the inspection
   * released is still on hand and refuses with the item and shortfall if not. That is a ledger
   * question, so the gate here is only "not already void".
   */
  protected canVoid(receipt: GoodsReceipt): boolean {
    return receipt.status !== 'Voided';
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
      message: this.translate.instant(
        receipt.status === 'Inspected' || receipt.status === 'PartiallyInspected'
          ? 'goodsReceipts.list.voidInspectedConfirmMessage'
          : 'goodsReceipts.list.voidConfirmMessage',
      ),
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

        // Advisory: a receipt still reads correctly if the pharmacy module cannot be reached.
        this.acceptanceService.forReceipt(id).subscribe({
          next: (rows) => this.acceptances.set(rows),
          error: () => this.acceptances.set([]),
        });
      },
      error: () => {
        this.toastService.error(this.translate.instant('goodsReceipts.detail.loadError'));
        this.receipt.set(null);
        this.loading.set(false);
      },
    });
  }
}
