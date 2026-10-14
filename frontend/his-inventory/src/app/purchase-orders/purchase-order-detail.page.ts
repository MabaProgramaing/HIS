import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, Router } from '@angular/router';
import { FormArray, FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {ConfirmDialogService, LocalizedNamePipe, PermissionService, PrintableDocumentComponent, ToastService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { MenuItem } from 'primeng/api';
import { Observable } from 'rxjs';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { DatePickerModule } from 'primeng/datepicker';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryDetailPageComponent } from '../shared/inventory-detail-page.component';
import { RecordActionsComponent } from '../shared/record-actions.component';
import { RecordActions } from '../shared/record-actions';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryRowActionsComponent } from '../shared/inventory-row-actions.component';
import { Item } from '../items/item.models';
import { ItemService } from '../items/item.service';
import {
  PACKAGE_CONDITIONS,
  PackageCondition,
  RECEIPT_DISCREPANCY_TYPES,
  ReceiptDiscrepancyType,
} from './goods-receipt.models';
import { GoodsReceiptService } from './goods-receipt.service';
import {
  PURCHASE_ORDER_STATUS_SEVERITY,
  PurchaseOrder,
  PurchaseOrderLifecycle,
  PurchaseOrderLine,
  PurchaseOrderStatus,
  SUPPLIER_CONFIRMATION_OUTCOMES,
  SupplierConfirmationOutcome,
  TagSeverity,
} from './purchase-order.models';
import { PurchaseOrderService } from './purchase-order.service';

@Component({
  selector: 'his-inventory-purchase-order-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    FormsModule,
    ReactiveFormsModule,
    InventoryPageComponent,
    InventoryDetailPageComponent,
    RecordActionsComponent,
    InventoryFormDialogComponent,
    InventoryRowActionsComponent,
    TabsModule,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    CardModule,
    CheckboxModule,
    DatePickerModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    TableModule,
    TagModule,
    PrintableDocumentComponent,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <his-inventory-page bare>
      @if (order(); as order) {
        <div class="purchase-order-detail no-print">
          <his-inventory-detail-page
            [title]="order.number"
            backLink="/purchase-orders"
            [backLabel]="'purchaseOrders.form.backToOrders' | translate"
          >
            <p-tag detail-status [severity]="severity(order.status)" [value]="statusLabel(order.status)" />

            <his-inventory-record-actions detail-actions [actions]="actions()" />

            <ng-container detail-facts>
              <div class="inventory-facts__item">
                <span class="inventory-facts__label">{{ 'common.supplier' | translate }}</span>
                <span class="inventory-facts__value">{{ order.supplierName | localizedName: order.supplierArabicName }}</span>
              </div>
              <div class="inventory-facts__item">
                <span class="inventory-facts__label">{{ 'common.warehouse' | translate }}</span>
                <span class="inventory-facts__value">{{ order.warehouseName | localizedName: order.warehouseArabicName }}</span>
              </div>
              <div class="inventory-facts__item">
                <span class="inventory-facts__label">{{ 'warehouseTransfers.detail.created' | translate }}</span>
                <span class="inventory-facts__value">{{ order.createdAt | date: 'medium' }}</span>
              </div>
              <!-- The order's own discount and tax, broken out. They were stored and displayed as
                   percentages but applied to nothing, so the only total anyone could see was the
                   pre-tax line sum -- which is not what the supplier invoices. -->
              @if (lifecycle(); as lc) {
                @if (lc.discountAmount || lc.taxAmount) {
                  <div class="inventory-facts__item">
                    <span class="inventory-facts__label">{{ 'purchaseOrders.lifecycle.grossTotal' | translate }}</span>
                    <span class="inventory-facts__value">{{ lc.grossTotal | number: '1.2-2' }}</span>
                  </div>
                }
                @if (lc.discountAmount) {
                  <div class="inventory-facts__item">
                    <span class="inventory-facts__label">{{ 'purchaseOrders.lifecycle.discountAmount' | translate }}</span>
                    <span class="inventory-facts__value">&minus;{{ lc.discountAmount | number: '1.2-2' }}</span>
                  </div>
                }
                @if (lc.taxAmount) {
                  <div class="inventory-facts__item">
                    <span class="inventory-facts__label">{{ 'purchaseOrders.lifecycle.taxAmount' | translate }}</span>
                    <span class="inventory-facts__value">{{ lc.taxAmount | number: '1.2-2' }}</span>
                  </div>
                }
                <div class="inventory-facts__item">
                  <span class="inventory-facts__label">{{ 'purchaseOrders.detail.total' | translate }}</span>
                  <span class="inventory-facts__value">{{ lc.netTotal | number: '1.2-2' }}</span>
                </div>
              } @else {
                <div class="inventory-facts__item">
                  <span class="inventory-facts__label">{{ 'purchaseOrders.detail.total' | translate }}</span>
                  <span class="inventory-facts__value">{{ orderTotal() | number: '1.2-2' }}</span>
                </div>
              }
              @if (lifecycle(); as lc) {
                <div class="inventory-facts__item">
                  <span class="inventory-facts__label">{{ 'purchaseOrders.lifecycle.openQuantity' | translate }}</span>
                  <span class="inventory-facts__value">{{ lc.totalOpenQuantity }}</span>
                </div>
                @if (lc.currency) {
                  <div class="inventory-facts__item">
                    <span class="inventory-facts__label">{{ 'purchaseOrders.lifecycle.currency' | translate }}</span>
                    <span class="inventory-facts__value">{{ lc.currency }}</span>
                  </div>
                }
                @if (lc.paymentTerms) {
                  <div class="inventory-facts__item">
                    <span class="inventory-facts__label">{{ 'purchaseOrders.lifecycle.paymentTerms' | translate }}</span>
                    <span class="inventory-facts__value">{{ lc.paymentTerms }}</span>
                  </div>
                }
                @if (lc.sentAt) {
                  <div class="inventory-facts__item">
                    <span class="inventory-facts__label">{{ 'purchaseOrders.lifecycle.sentAt' | translate }}</span>
                    <span class="inventory-facts__value">{{ lc.sentAt | date: 'medium' }}</span>
                  </div>
                }
              }
            </ng-container>

            <ng-container detail-banners>
              @if (lifecycle()?.closureExplanation; as explanation) {
                <p-message severity="info" [closable]="false">{{ explanation }}</p-message>
              }
            </ng-container>

            <!-- Four collection-shaped children that used to be stacked down a thousand-line page,
                 each needing a scroll to discover whether it held anything. As tabs they are one
                 click away and their counts are visible without opening them. -->
            <p-tabs value="lines">
              <p-tablist>
                <p-tab value="lines">
                  {{ 'purchaseOrders.detail.orderLines' | translate }}
                  <span class="inventory-tab-count">{{ order.lines.length }}</span>
                </p-tab>
                @if (canReceive(order) && permissionService.hasPermission('inventory:goods-receipts:write')) {
                  <p-tab value="receive">{{ 'purchaseOrders.detail.receiveGoods' | translate }}</p-tab>
                }
                @if (lifecycle()) {
                  <p-tab value="progress">{{ 'purchaseOrders.lifecycle.openByLine' | translate }}</p-tab>
                  @if (historyCount(); as count) {
                    <p-tab value="history">
                      {{ 'purchaseOrders.lifecycle.title' | translate }}
                      <span class="inventory-tab-count">{{ count }}</span>
                    </p-tab>
                  }
                }
              </p-tablist>

              <p-tabpanels>
                <p-tabpanel value="lines">

                  <div class="purchase-order-detail__card">
                    <p-table [value]="order.lines" dataKey="id" styleClass="inventory-table">
                      <ng-template #header>
                        <tr>
                          <th>{{ 'common.item' | translate }}</th>
                          <th>{{ 'purchaseOrders.detail.ordered' | translate }}</th>
                          <th>{{ 'goodsReceipts.list.bonus' | translate }}</th>
                          <th>{{ 'purchaseOrders.detail.received' | translate }}</th>
                          <th>{{ 'purchaseOrders.detail.remaining' | translate }}</th>
                          <th></th>
                        </tr>
                      </ng-template>
                      <ng-template #body let-line>
                        <tr>
                          <td>{{ line.itemCode }}</td>
                          <td>{{ line.orderedQuantity }}</td>
                          <td>{{ line.bonusQuantity ?? '—' }}</td>
                          <td>{{ line.receivedQuantity }}</td>
                          <td>{{ line.orderedQuantity + (line.bonusQuantity ?? 0) - line.receivedQuantity }}</td>
                          <td class="inventory-numeric">
                            <his-inventory-row-actions
                              [items]="lineActions(line)"
                              [label]="'purchaseOrders.lifecycle.lineActions' | translate: { item: line.itemCode }"
                            />
                          </td>
                        </tr>
                      </ng-template>
                    </p-table>
                  </div>

                </p-tabpanel>

                @if (canReceive(order) && permissionService.hasPermission('inventory:goods-receipts:write')) {
                  <p-tabpanel value="receive">

                        <p class="purchase-order-detail__section-hint">
                          {{ 'purchaseOrders.detail.receiveGoodsHint' | translate }}
                        </p>
                        <form [formGroup]="receiveForm" (ngSubmit)="receiveGoods(order.id)" class="purchase-order-detail__receive-form">
                          <div class="purchase-order-detail__receive-header">
                            <label class="inventory-field" for="po-detail-reference">
                              {{ 'warehouseTransfers.form.referenceNumber' | translate }}
                              <input id="po-detail-reference" pInputText formControlName="referenceNumber" [placeholder]="'common.referencePlaceholder' | translate" />
                            </label>

                            <label class="inventory-field" for="po-detail-delivery-note">
                              {{ 'goodsReceipts.form.deliveryNoteNumber' | translate }}
                              <input id="po-detail-delivery-note" pInputText formControlName="deliveryNoteNumber" [placeholder]="'goodsReceipts.form.deliveryNoteNumberPlaceholder' | translate" />
                            </label>

                            <label class="inventory-field" for="po-detail-invoice-ref">
                              {{ 'goodsReceipts.form.invoiceReference' | translate }}
                              <input id="po-detail-invoice-ref" pInputText formControlName="invoiceReference" [placeholder]="'goodsReceipts.form.invoiceReferencePlaceholder' | translate" />
                            </label>

                            <label class="inventory-field" for="po-detail-package-condition">
                              {{ 'goodsReceipts.form.packageCondition' | translate }}
                              <p-select
                                inputId="po-detail-package-condition"
                                [placeholder]="'goodsReceipts.form.packageConditionPlaceholder' | translate"
                                formControlName="packageCondition"
                                [options]="packageConditionOptions()"
                                optionLabel="label"
                                optionValue="value"
                              />
                            </label>

                            @if (receiveForm.value.packageCondition !== 'Intact') {
                              <label class="inventory-field" for="po-detail-condition-note">
                                {{ 'goodsReceipts.form.packageConditionNote' | translate }}
                                <input id="po-detail-condition-note" pInputText formControlName="packageConditionNote" [placeholder]="'goodsReceipts.form.packageConditionNotePlaceholder' | translate" />
                              </label>
                            }

                            <label class="inventory-field" for="po-detail-temperature">
                              {{ 'goodsReceipts.form.recordedTemperature' | translate }}
                              <input id="po-detail-temperature" pInputText type="number" step="0.1" formControlName="recordedTemperatureCelsius" [placeholder]="'goodsReceipts.form.recordedTemperaturePlaceholder' | translate" />
                            </label>

                            <label class="inventory-checkbox" for="po-detail-cold-chain">
                              <p-checkbox inputId="po-detail-cold-chain" formControlName="coldChainIntact" [binary]="true" />
                              {{ 'goodsReceipts.form.coldChainIntact' | translate }}
                            </label>

                            <label class="inventory-field" for="po-detail-receive-notes">
                              {{ 'common.notes' | translate }}
                              <input id="po-detail-receive-notes" pInputText formControlName="notes" [placeholder]="'common.notesPlaceholder' | translate" />
                            </label>
                          </div>

                          <div formArrayName="lines">
                            @for (lineGroup of receiveLines.controls; track $index; let i = $index) {
                              <div [formGroupName]="i" class="purchase-order-detail__receive-line">
                                <div class="purchase-order-detail__receive-line-header">
                                  <span>{{ remainingLines()[i].itemCode }} ({{ 'purchaseOrders.detail.remaining' | translate }}: {{ remainingLines()[i].remaining }})</span>
                                  <span class="purchase-order-detail__receive-line-total">
                                    {{ 'goodsReceipts.form.batchTotal' | translate }}: {{ batchTotal(i) | number: '1.0-4' }}
                                  </span>
                                  <p-button
                                    type="button"
                                    size="small"
                                    severity="secondary"
                                    [text]="true"
                                    [label]="'goodsReceipts.form.addBatch' | translate"
                                    (onClick)="addBatch(i)"
                                  />
                                </div>

                                <div formArrayName="batches">
                                  @for (batchGroup of batchesFor(i).controls; track $index; let b = $index) {
                                    <div [formGroupName]="b" class="purchase-order-detail__receive-batch">
                                      <label class="inventory-checkbox" [attr.for]="'po-detail-line-cartons-' + i + '-' + b">
                                        <p-checkbox [inputId]="'po-detail-line-cartons-' + i + '-' + b" formControlName="enterInCartons" [binary]="true" />
                                        {{ 'purchaseOrders.detail.byCarton' | translate }}
                                      </label>

                                      @if (batchGroup.value.enterInCartons) {
                                        <label class="inventory-field" [attr.for]="'po-detail-line-qty-ctn-' + i + '-' + b">
                                          {{ 'purchaseOrders.form.quantityCartons' | translate }}
                                          <input [id]="'po-detail-line-qty-ctn-' + i + '-' + b" pInputText type="number" formControlName="quantityInCartons" [placeholder]="'common.quantityPlaceholder' | translate" />
                                        </label>
                                        @if (!itemHasCartonFactor(i)) {
                                          <span class="purchase-order-detail__error">{{ 'purchaseOrders.form.noCartonFactor' | translate }}</span>
                                        }
                                      } @else {
                                        <label class="inventory-field" [attr.for]="'po-detail-line-qty-' + i + '-' + b">
                                          {{ 'common.quantity' | translate }}
                                          <input [id]="'po-detail-line-qty-' + i + '-' + b" pInputText type="number" formControlName="quantity" [placeholder]="'common.quantityPlaceholder' | translate" />
                                        </label>
                                      }

                                      <label class="inventory-field" [attr.for]="'po-detail-line-bonus-' + i + '-' + b">
                                        {{ 'purchaseOrders.form.bonusQuantity' | translate }}
                                        <input
                                          [id]="'po-detail-line-bonus-' + i + '-' + b"
                                          pInputText
                                          type="number"
                                          min="0"
                                          formControlName="bonusQuantity"
                                          [placeholder]="'purchaseOrders.form.bonusQuantityPlaceholder' | translate"
                                        />
                                      </label>

                                      <label class="inventory-field" [attr.for]="'po-detail-line-lot-' + i + '-' + b">
                                        {{ 'purchaseOrders.detail.lotBatchNumber' | translate }}
                                        @if (lineRequiresLot(i)) {
                                          <span class="purchase-order-detail__required" aria-hidden="true">*</span>
                                        }
                                        <input [id]="'po-detail-line-lot-' + i + '-' + b" pInputText formControlName="lotNumber" [placeholder]="'goodsReceipts.form.lotNumberPlaceholder' | translate" />
                                      </label>

                                      <label class="inventory-field" [attr.for]="'po-detail-line-expiry-' + i + '-' + b">
                                        {{ 'issues.form.expiryDate' | translate }}
                                        @if (lineRequiresExpiry(i)) {
                                          <span class="purchase-order-detail__required" aria-hidden="true">*</span>
                                        }
                                        <p-datepicker [inputId]="'po-detail-line-expiry-' + i + '-' + b" formControlName="expiryDate" dateFormat="yy-mm-dd" [placeholder]="'common.datePlaceholder' | translate" />
                                      </label>

                                      <label class="inventory-field" [attr.for]="'po-detail-line-mfg-' + i + '-' + b">
                                        {{ 'goodsReceipts.form.manufacturingDate' | translate }}
                                        <p-datepicker [inputId]="'po-detail-line-mfg-' + i + '-' + b" formControlName="manufacturingDate" dateFormat="yy-mm-dd" [placeholder]="'common.datePlaceholder' | translate" />
                                      </label>

                                      <label class="inventory-field" [attr.for]="'po-detail-line-origin-' + i + '-' + b">
                                        {{ 'goodsReceipts.form.countryOfOrigin' | translate }}
                                        <input [id]="'po-detail-line-origin-' + i + '-' + b" pInputText formControlName="countryOfOrigin" />
                                      </label>

                                      @if (batchesFor(i).length > 1) {
                                        <p-button
                                          type="button"
                                          size="small"
                                          severity="danger"
                                          [text]="true"
                                          [label]="'goodsReceipts.form.removeBatch' | translate"
                                          (onClick)="removeBatch(i, b)"
                                        />
                                      }
                                    </div>
                                  }
                                </div>
                              </div>
                            }
                          </div>

                          <div class="purchase-order-detail__discrepancies" formArrayName="discrepancies">
                            <div class="purchase-order-detail__receive-line-header">
                              <span>{{ 'goodsReceipts.form.discrepancies' | translate }}</span>
                              <p-button
                                type="button"
                                size="small"
                                severity="secondary"
                                [text]="true"
                                [label]="'goodsReceipts.form.addDiscrepancy' | translate"
                                (onClick)="addDiscrepancy()"
                              />
                            </div>

                            @for (discrepancyGroup of receiveDiscrepancies.controls; track $index; let d = $index) {
                              <div [formGroupName]="d" class="purchase-order-detail__receive-batch">
                                <label class="inventory-field" [attr.for]="'po-detail-disc-type-' + d">
                                  {{ 'goodsReceipts.form.discrepancyType' | translate }}
                                  <p-select
                                    [inputId]="'po-detail-disc-type-' + d"
                                    [placeholder]="'common.choosePlaceholder' | translate"
                                    formControlName="type"
                                    [options]="discrepancyTypeOptions()"
                                    optionLabel="label"
                                    optionValue="value"
                                  />
                                </label>

                                <label class="inventory-field" [attr.for]="'po-detail-disc-desc-' + d">
                                  {{ 'common.description' | translate }} <span class="purchase-order-detail__required" aria-hidden="true">*</span>
                                  <input [id]="'po-detail-disc-desc-' + d" pInputText formControlName="description" [placeholder]="'goodsReceipts.form.discrepancyDescriptionPlaceholder' | translate" />
                                </label>

                                <label class="inventory-field" [attr.for]="'po-detail-disc-expected-' + d">
                                  {{ 'goodsReceipts.form.expectedQuantity' | translate }}
                                  <input [id]="'po-detail-disc-expected-' + d" pInputText type="number" min="0" formControlName="expectedQuantity" [placeholder]="'common.quantityPlaceholder' | translate" />
                                </label>

                                <label class="inventory-field" [attr.for]="'po-detail-disc-actual-' + d">
                                  {{ 'goodsReceipts.form.actualQuantity' | translate }}
                                  <input [id]="'po-detail-disc-actual-' + d" pInputText type="number" min="0" formControlName="actualQuantity" [placeholder]="'common.quantityPlaceholder' | translate" />
                                </label>

                                <label class="inventory-field" [attr.for]="'po-detail-disc-damaged-' + d">
                                  {{ 'goodsReceipts.form.damagedQuantity' | translate }}
                                  <input [id]="'po-detail-disc-damaged-' + d" pInputText type="number" min="0" formControlName="damagedQuantity" [placeholder]="'common.quantityPlaceholder' | translate" />
                                </label>

                                <p-button
                                  type="button"
                                  size="small"
                                  severity="danger"
                                  [text]="true"
                                  [label]="'goodsReceipts.form.removeDiscrepancy' | translate"
                                  (onClick)="removeDiscrepancy(d)"
                                />
                              </div>
                            }
                          </div>

                          <p-message severity="info" [closable]="false">
                            {{ 'goodsReceipts.form.pendingInspectionHint' | translate }}
                          </p-message>

                          <p-button
                            type="submit"
                            [loading]="receiving()"
                            [disabled]="receiveForm.invalid"
                            [label]="'purchaseOrders.detail.confirmReceipt' | translate"
                          />
                        </form>
                  </p-tabpanel>
                }

                @if (lifecycle(); as lc) {
                  <p-tabpanel value="progress">

                      <p-table [value]="lc.lines" styleClass="inventory-table">
                        <ng-template #header>
                          <tr>
                            <th>{{ 'common.item' | translate }}</th>
                            <th>{{ 'purchaseOrders.lifecycle.ordered' | translate }}</th>
                            <th>{{ 'purchaseOrders.lifecycle.received' | translate }}</th>
                            <th>{{ 'purchaseOrders.lifecycle.rejected' | translate }}</th>
                            <th>{{ 'purchaseOrders.lifecycle.returned' | translate }}</th>
                            <th>{{ 'purchaseOrders.lifecycle.open' | translate }}</th>
                          </tr>
                        </ng-template>
                        <ng-template #body let-line>
                          <tr>
                            <td>{{ line.itemCode }}</td>
                            <td>{{ line.orderedQuantity }}</td>
                            <td>{{ line.receivedQuantity }}</td>
                            <td>{{ line.rejectedQuantity }}</td>
                            <td>{{ line.returnedQuantity }}</td>
                            <td>{{ line.openQuantity }}</td>
                          </tr>
                        </ng-template>
                      </p-table>

                  </p-tabpanel>

                  @if (historyCount()) {
                    <p-tabpanel value="history">

                        @if (lc.deliverySchedules.length > 0) {
                          <h3>{{ 'purchaseOrders.lifecycle.deliverySchedules' | translate }}</h3>
                          <p-table [value]="lc.deliverySchedules" styleClass="inventory-table">
                            <ng-template #header>
                              <tr>
                                <th>{{ 'purchaseOrders.lifecycle.quantity' | translate }}</th>
                                <th>{{ 'purchaseOrders.lifecycle.requestedDate' | translate }}</th>
                                <th>{{ 'purchaseOrders.lifecycle.confirmedDate' | translate }}</th>
                              </tr>
                            </ng-template>
                            <ng-template #body let-schedule>
                              <tr>
                                <td>{{ schedule.quantity }}</td>
                                <td>{{ schedule.requestedDate | date: 'yyyy-MM-dd' }}</td>
                                <td>
                                  @if (schedule.confirmedDate) {
                                    {{ schedule.confirmedDate | date: 'yyyy-MM-dd' }}
                                    @if (schedule.confirmedDate > schedule.requestedDate) {
                                      <p-tag severity="warn" [value]="'purchaseOrders.lifecycle.delayed' | translate" />
                                    }
                                  } @else {
                                    —
                                  }
                                </td>
                              </tr>
                            </ng-template>
                          </p-table>
                        }

                        @if (lc.amendments.length > 0) {
                          <h3>{{ 'purchaseOrders.lifecycle.amendments' | translate }}</h3>
                          <p-table [value]="lc.amendments" styleClass="inventory-table">
                            <ng-template #header>
                              <tr>
                                <th>#</th>
                                <th>{{ 'purchaseOrders.lifecycle.changeSummary' | translate }}</th>
                                <th>{{ 'purchaseOrders.lifecycle.reason' | translate }}</th>
                                <th>{{ 'purchaseOrders.lifecycle.amendedAt' | translate }}</th>
                              </tr>
                            </ng-template>
                            <ng-template #body let-amendment>
                              <tr>
                                <td>{{ amendment.amendmentNumber }}</td>
                                <td>{{ amendment.changeSummary }}</td>
                                <td>{{ amendment.reason || '—' }}</td>
                                <td>{{ amendment.amendedAt | date: 'medium' }}</td>
                              </tr>
                            </ng-template>
                          </p-table>
                        }

                        @if (lc.confirmations.length > 0) {
                          <h3>{{ 'purchaseOrders.lifecycle.confirmations' | translate }}</h3>
                          <p-table [value]="lc.confirmations" styleClass="inventory-table">
                            <ng-template #header>
                              <tr>
                                <th>{{ 'purchaseOrders.lifecycle.confirmationDate' | translate }}</th>
                                <th>{{ 'purchaseOrders.lifecycle.supplierReference' | translate }}</th>
                                <th>{{ 'purchaseOrders.lifecycle.confirmedLines' | translate }}</th>
                              </tr>
                            </ng-template>
                            <ng-template #body let-confirmation>
                              <tr>
                                <td>{{ confirmation.confirmationDate | date: 'yyyy-MM-dd' }}</td>
                                <td>{{ confirmation.supplierReference || '—' }}</td>
                                <td>{{ confirmation.lines.length }}</td>
                              </tr>
                            </ng-template>
                          </p-table>
                        }
                    </p-tabpanel>
                  }
                }
              </p-tabpanels>
            </p-tabs>
          </his-inventory-detail-page>
        </div>

        <div class="print-only">
          <gl-printable-document [title]="printTitle(order)" [subtitle]="statusLabel(order.status)">
            <dl class="purchase-order-detail__print-meta">
              <dt>{{ 'common.supplier' | translate }}</dt>
              <dd>{{ order.supplierName | localizedName: order.supplierArabicName }}</dd>
              <dt>{{ 'common.warehouse' | translate }}</dt>
              <dd>{{ order.warehouseName | localizedName: order.warehouseArabicName }}</dd>
              <dt>{{ 'warehouseTransfers.detail.created' | translate }}</dt>
              <dd>{{ order.createdAt | date: 'medium' }}</dd>
            </dl>

            <table class="purchase-order-detail__print-table">
              <thead>
                <tr>
                  <th>{{ 'common.item' | translate }}</th>
                  <th>{{ 'purchaseOrders.detail.ordered' | translate }}</th>
                  <th>{{ 'goodsReceipts.list.bonus' | translate }}</th>
                  <th>{{ 'stockValuation.unitCost' | translate }}</th>
                  <th>{{ 'purchaseOrders.detail.lineTotal' | translate }}</th>
                </tr>
              </thead>
              <tbody>
                @for (line of order.lines; track line.id) {
                  <tr>
                    <td>{{ line.itemCode }}</td>
                    <td>{{ line.orderedQuantity }}</td>
                    <td>{{ line.bonusQuantity ?? '—' }}</td>
                    <td>{{ line.unitCost !== null ? (line.unitCost | number: '1.2-2') : '—' }}</td>
                    <td>{{ line.unitCost !== null ? (line.unitCost * line.orderedQuantity | number: '1.2-2') : '—' }}</td>
                  </tr>
                }
              </tbody>
              <tfoot>
                <tr>
                  <td colspan="4">{{ 'purchaseOrders.detail.total' | translate }}</td>
                  <td>{{ orderTotal() | number: '1.2-2' }}</td>
                </tr>
              </tfoot>
            </table>
          </gl-printable-document>
        </div>
      } @else {
        <p>{{ 'common.loading' | translate }}</p>
      }
    
      <!-- Terms are settable only while the order is Draft; afterwards the same fields are reached
           through an amendment, which is why they are two dialogs rather than one form. The source
           references are passed straight back because the command sets them unconditionally, and
           sending null would quietly detach the order from the requisition that produced it. -->
      <his-inventory-form-dialog
        [(visible)]="settingTerms"
        [header]="'purchaseOrders.lifecycle.setTerms' | translate"
        [saving]="lifecycleActing()"
        [submitLabel]="'common.save' | translate"
        (submitted)="submitTerms()"
      >
        <div [formGroup]="termsForm" class="inventory-control-grid">
          <label class="inventory-field" for="terms-currency">
            {{ 'purchaseOrders.lifecycle.currency' | translate }}
            <input id="terms-currency" pInputText formControlName="currency" maxlength="3" />
          </label>
          <label class="inventory-field" for="terms-payment">
            {{ 'purchaseOrders.lifecycle.paymentTerms' | translate }}
            <input id="terms-payment" pInputText formControlName="paymentTerms" />
          </label>
          <label class="inventory-field" for="terms-delivery">
            {{ 'purchaseOrders.lifecycle.deliveryTerms' | translate }}
            <input id="terms-delivery" pInputText formControlName="deliveryTerms" />
          </label>
          <label class="inventory-field" for="terms-tax">
            {{ 'purchaseOrders.lifecycle.taxPercent' | translate }}
            <input id="terms-tax" pInputText type="number" min="0" step="0.01" formControlName="taxPercent" [placeholder]="'common.percentPlaceholder' | translate" />
          </label>
          <label class="inventory-field" for="terms-discount">
            {{ 'purchaseOrders.lifecycle.discountPercent' | translate }}
            <input id="terms-discount" pInputText type="number" min="0" step="0.01" formControlName="discountPercent" [placeholder]="'common.percentPlaceholder' | translate" />
          </label>
        </div>
      </his-inventory-form-dialog>

      <his-inventory-form-dialog
        [visible]="scheduleTarget() !== null"
        (visibleChange)="!$event && scheduleTarget.set(null)"
        [header]="'purchaseOrders.lifecycle.addDeliverySchedule' | translate"
        [saving]="lifecycleActing()"
        [submitDisabled]="scheduleForm.invalid"
        [submitLabel]="'common.save' | translate"
        (submitted)="submitSchedule()"
      >
        <p class="inventory-section-hint">{{ scheduleTarget()?.itemCode }}</p>

        <div [formGroup]="scheduleForm" class="inventory-control-grid">
          <label class="inventory-field" for="schedule-quantity">
            {{ 'purchaseOrders.lifecycle.quantity' | translate }} <span aria-hidden="true">*</span>
            <input id="schedule-quantity" pInputText type="number" min="0.0001" step="0.0001" formControlName="quantity" [placeholder]="'common.quantityPlaceholder' | translate" />
          </label>
          <label class="inventory-field" for="schedule-date">
            {{ 'purchaseOrders.lifecycle.requestedDate' | translate }} <span aria-hidden="true">*</span>
            <p-datepicker inputId="schedule-date" formControlName="requestedDate" dateFormat="yy-mm-dd" [showIcon]="true" [placeholder]="'common.datePlaceholder' | translate" />
          </label>
          <label class="inventory-field" for="schedule-note">
            {{ 'common.notes' | translate }}
            <input id="schedule-note" pInputText formControlName="note" [placeholder]="'common.notesPlaceholder' | translate" />
          </label>
        </div>

        <p class="inventory-section-hint">{{ 'purchaseOrders.lifecycle.scheduleHint' | translate }}</p>
      </his-inventory-form-dialog>

      <his-inventory-form-dialog
        [(visible)]="amending"
        [header]="'purchaseOrders.lifecycle.amend' | translate"
        [saving]="lifecycleActing()"
        [submitDisabled]="amendForm.invalid"
        [submitLabel]="'purchaseOrders.lifecycle.amend' | translate"
        (submitted)="submitAmend()"
      >
        <div [formGroup]="amendForm" class="inventory-control-grid">
          <label class="inventory-field" for="amend-summary">
            {{ 'purchaseOrders.lifecycle.changeSummary' | translate }} <span aria-hidden="true">*</span>
            <input id="amend-summary" pInputText formControlName="changeSummary" [placeholder]="'purchaseOrders.lifecycle.changeSummaryPlaceholder' | translate" />
          </label>
          <label class="inventory-field" for="amend-reason">
            {{ 'purchaseOrders.lifecycle.reason' | translate }}
            <input id="amend-reason" pInputText formControlName="reason" [placeholder]="'common.reasonPlaceholder' | translate" />
          </label>
          <label class="inventory-field" for="amend-currency">
            {{ 'purchaseOrders.lifecycle.currency' | translate }}
            <input id="amend-currency" pInputText formControlName="currency" maxlength="3" />
          </label>
          <label class="inventory-field" for="amend-payment">
            {{ 'purchaseOrders.lifecycle.paymentTerms' | translate }}
            <input id="amend-payment" pInputText formControlName="paymentTerms" />
          </label>
          <label class="inventory-field" for="amend-delivery">
            {{ 'purchaseOrders.lifecycle.deliveryTerms' | translate }}
            <input id="amend-delivery" pInputText formControlName="deliveryTerms" />
          </label>
          <label class="inventory-field" for="amend-tax">
            {{ 'purchaseOrders.lifecycle.taxPercent' | translate }}
            <input id="amend-tax" pInputText type="number" min="0" step="0.01" formControlName="taxPercent" [placeholder]="'common.percentPlaceholder' | translate" />
          </label>
          <label class="inventory-field" for="amend-discount">
            {{ 'purchaseOrders.lifecycle.discountPercent' | translate }}
            <input id="amend-discount" pInputText type="number" min="0" step="0.01" formControlName="discountPercent" [placeholder]="'common.percentPlaceholder' | translate" />
          </label>
        </div>

        <p class="inventory-section-hint">{{ 'purchaseOrders.lifecycle.amendHint' | translate }}</p>
      </his-inventory-form-dialog>

      <!-- Wide, because the supplier answers line by line and the answer is the point: a partial
           confirmation, a substitute or an outright refusal all land here, and a confirmed date
           later than the one asked for is what raises the delay. -->
      <his-inventory-form-dialog
        [(visible)]="confirming"
        size="wide"
        [header]="'purchaseOrders.lifecycle.recordConfirmation' | translate"
        [saving]="lifecycleActing()"
        [submitDisabled]="confirmationForm.invalid"
        [submitLabel]="'purchaseOrders.lifecycle.recordConfirmation' | translate"
        (submitted)="submitConfirmation()"
      >
        <div [formGroup]="confirmationForm" class="inventory-control-grid">
          <label class="inventory-field" for="confirmation-date">
            {{ 'purchaseOrders.lifecycle.confirmationDate' | translate }} <span aria-hidden="true">*</span>
            <p-datepicker inputId="confirmation-date" formControlName="confirmationDate" dateFormat="yy-mm-dd" [showIcon]="true" [placeholder]="'common.datePlaceholder' | translate" />
          </label>
          <label class="inventory-field" for="confirmation-reference">
            {{ 'purchaseOrders.lifecycle.supplierReference' | translate }}
            <input id="confirmation-reference" pInputText formControlName="supplierReference" [placeholder]="'purchaseOrders.lifecycle.supplierReferencePlaceholder' | translate" />
          </label>
          <label class="inventory-field" for="confirmation-note">
            {{ 'common.notes' | translate }}
            <input id="confirmation-note" pInputText formControlName="note" [placeholder]="'common.notesPlaceholder' | translate" />
          </label>
        </div>

        <p class="inventory-section-hint">{{ 'purchaseOrders.lifecycle.confirmationHint' | translate }}</p>

        <p-table [value]="confirmationLines()" dataKey="purchaseOrderLineId" styleClass="inventory-table">
          <ng-template #header>
            <tr>
              <th>{{ 'common.item' | translate }}</th>
              <th class="inventory-numeric">{{ 'purchaseOrders.detail.ordered' | translate }}</th>
              <th>{{ 'purchaseOrders.lifecycle.outcome' | translate }}</th>
              <th class="inventory-numeric">{{ 'purchaseOrders.lifecycle.confirmedQuantity' | translate }}</th>
              <th>{{ 'purchaseOrders.lifecycle.expectedDeliveryDate' | translate }}</th>
              <th>{{ 'purchaseOrders.lifecycle.substituteDescription' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-line>
            <tr>
              <td>{{ line.itemCode }}</td>
              <td class="inventory-numeric">{{ line.orderedQuantity }}</td>
              <td>
                <p-select
                  [options]="confirmationOutcomeOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [ariaLabel]="'purchaseOrders.lifecycle.outcome' | translate"
                  [ngModel]="line.outcome"
                  (ngModelChange)="updateConfirmationLine(line.purchaseOrderLineId, { outcome: $event })"
                  [ngModelOptions]="{ standalone: true }"
                />
              </td>
              <td class="inventory-numeric">
                <input
                  pInputText
                  type="number"
                  min="0"
                  step="0.0001"
                  [attr.aria-label]="'purchaseOrders.lifecycle.confirmedQuantity' | translate"
                  [ngModel]="line.confirmedQuantity"
                  (ngModelChange)="updateConfirmationLine(line.purchaseOrderLineId, { confirmedQuantity: $event })"
                  [ngModelOptions]="{ standalone: true }"
                />
              </td>
              <td>
                <p-datepicker
                  dateFormat="yy-mm-dd"
                  [showIcon]="true"
                  [ariaLabel]="'purchaseOrders.lifecycle.expectedDeliveryDate' | translate"
                  [ngModel]="line.expectedDeliveryDate"
                  (ngModelChange)="updateConfirmationLine(line.purchaseOrderLineId, { expectedDeliveryDate: $event })"
                  [ngModelOptions]="{ standalone: true }"
                />
              </td>
              <td>
                <input
                  pInputText
                  [attr.aria-label]="'purchaseOrders.lifecycle.substituteDescription' | translate"
                  [disabled]="line.outcome !== 'SubstituteProposed'"
                  [ngModel]="line.substituteDescription"
                  (ngModelChange)="updateConfirmationLine(line.purchaseOrderLineId, { substituteDescription: $event })"
                  [ngModelOptions]="{ standalone: true }"
                />
              </td>
            </tr>
          </ng-template>
        </p-table>
      </his-inventory-form-dialog>
    </his-inventory-page>
  `,
  styleUrl: './purchase-order-detail.page.scss',
})
export class PurchaseOrderDetailPage {
  private readonly purchaseOrderService = inject(PurchaseOrderService);
  private readonly goodsReceiptService = inject(GoodsReceiptService);
  private readonly itemService = inject(ItemService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);
  protected readonly permissionService = inject(PermissionService);

  private readonly statusLabelKeyByValue: Record<PurchaseOrderStatus, string> = {
    Draft: 'purchaseOrders.list.statusDraft',
    Submitted: 'purchaseOrders.list.statusSubmitted',
    PendingExternalApproval: 'purchaseOrders.list.statusPendingExternalApproval',
    Approved: 'purchaseOrders.list.statusApproved',
    Sent: 'purchaseOrders.list.statusSent',
    SupplierConfirmed: 'purchaseOrders.list.statusSupplierConfirmed',
    PartiallyReceived: 'purchaseOrders.list.statusPartiallyReceived',
    Received: 'purchaseOrders.list.statusReceived',
    FullyReceived: 'purchaseOrders.list.statusFullyReceived',
    Closed: 'purchaseOrders.list.statusClosed',
    Cancelled: 'purchaseOrders.list.statusCancelled',
  };

  protected readonly order = signal<PurchaseOrder | null>(null);
  protected readonly lifecycle = signal<PurchaseOrderLifecycle | null>(null);
  protected readonly lifecycleActing = signal(false);
  protected readonly items = signal<Item[]>([]);
  protected readonly actioning = signal(false);
  protected readonly receiving = signal(false);

  protected readonly remainingLines = computed(() => {
    const order = this.order();

    if (!order) {
      return [];
    }

    return order.lines
      .filter((line) => line.receivedQuantity < line.orderedQuantity + (line.bonusQuantity ?? 0))
      .map((line) => ({ ...line, remaining: line.orderedQuantity + (line.bonusQuantity ?? 0) - line.receivedQuantity }));
  });

  protected readonly receiveForm = this.formBuilder.nonNullable.group({
    referenceNumber: [''],
    deliveryNoteNumber: [''],
    invoiceReference: [''],
    packageCondition: ['Intact' as PackageCondition],
    packageConditionNote: [''],
    recordedTemperatureCelsius: [null as number | null],
    coldChainIntact: [null as boolean | null],
    notes: [''],
    lines: this.formBuilder.array<ReturnType<typeof this.createReceiveLineGroup>>([]),
    discrepancies: this.formBuilder.array<ReturnType<typeof this.createDiscrepancyGroup>>([]),
  });

  protected get receiveLines(): FormArray {
    return this.receiveForm.controls.lines;
  }

  constructor() {
    this.itemService.list(null, null).subscribe((page) => this.items.set([...page.items]));

    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.load(id);
    }
  }

  /**
   * The whole purchase-order lifecycle, in one place, as one primary action per status.
   *
   * It used to be spread across inline status branches in two separate action bars three hundred
   * lines apart -- the second one, holding Send and Close, invisible to anyone who did not scroll
   * to the bottom of a thousand-line page. Between them they rendered three distinct Cancel buttons
   * on three different branches, each beside a constructive action of equal visual weight.
   */
  protected readonly actions = computed<RecordActions>(() => {
    const order = this.order();

    if (!order) {
      return { primary: null, overflow: [] };
    }

    const canWrite = this.permissionService.hasPermission('inventory:purchase-orders:write');
    const canUpdate = this.permissionService.hasPermission('inventory:purchase-orders:update');
    const canClose = this.permissionService.hasPermission('inventory:purchase-orders:close');
    const busy = this.actioning() || this.lifecycleActing();

    const print = {
      label: this.translate.instant('goodsReceipts.list.print'),
      icon: 'pi pi-print',
      command: () => this.print(),
    };

    // Cancelling an order is destructive and irreversible, so it sits last in the overflow rather
    // than beside Submit or Approve, and it keeps the confirmation it already had.
    const cancel = {
      label: this.translate.instant('common.cancel'),
      icon: 'pi pi-times',
      styleClass: 'inventory-menu-item--danger',
      command: () => this.cancel(order.id),
    };

    const terms = {
      label: this.translate.instant('purchaseOrders.lifecycle.setTerms'),
      icon: 'pi pi-percentage',
      command: () => this.startTerms(),
    };

    // An approved order is changed by amendment, never in place, so this is the counterpart of
    // Terms above rather than a second way to do the same thing.
    const amend = {
      label: this.translate.instant('purchaseOrders.lifecycle.amend'),
      icon: 'pi pi-file-edit',
      command: () => this.startAmend(),
    };

    const canAmend = this.permissionService.hasPermission('inventory:purchase-orders:amend');

    // The handheld layout of the receive tab: one scan field, big targets (HIS-038).
    const receiveWithScanner = {
      label: this.translate.instant('scanner.openReceive'),
      icon: 'pi pi-barcode',
      visible: this.canReceive(order) && this.permissionService.hasPermission('inventory:goods-receipts:write'),
      command: () => this.router.navigate(['/purchase-orders', order.id, 'scan']),
    };

    const overflow = (...extra: MenuItem[]): MenuItem[] => [print, receiveWithScanner, ...extra];

    switch (order.status) {
      case 'Draft':
        return {
          primary: canWrite
            ? {
                labelKey: 'purchaseOrders.detail.submit',
                busy,
                run: () => this.submit(order.id),
              }
            : null,
          secondary: canUpdate
            ? { labelKey: 'common.edit', icon: 'pi pi-pencil', run: () => this.editOrder(order.id) }
            : undefined,
          overflow: canWrite ? overflow(terms, cancel) : overflow(),
        };

      case 'Submitted':
        return {
          primary: canWrite
            ? { labelKey: 'purchaseOrders.detail.approve', busy, run: () => this.approve(order.id) }
            : null,
          overflow: canWrite ? overflow(cancel) : overflow(),
        };

      // Sent and SupplierConfirmed both wait on the supplier, and recording what came back is
      // the only thing anyone can do about it from here. A second confirmation is normal: a
      // supplier who first confirmed eight of ten later says when the other two arrive.
      case 'Sent':
      case 'SupplierConfirmed':
        return {
          primary: this.permissionService.hasPermission('inventory:purchase-orders:confirm')
            ? { labelKey: 'purchaseOrders.lifecycle.recordConfirmation', busy, run: () => this.startConfirmation() }
            : null,
          overflow: canAmend ? overflow(amend, ...(canWrite ? [cancel] : [])) : overflow(...(canWrite ? [cancel] : [])),
        };

      case 'Approved':
        return {
          primary: canWrite
            ? { labelKey: 'purchaseOrders.lifecycle.send', busy, run: () => this.sendOrder() }
            : null,
          overflow: canAmend ? overflow(amend, ...(canWrite ? [cancel] : [])) : overflow(...(canWrite ? [cancel] : [])),
        };

      case 'PartiallyReceived':
        return {
          primary: null,
          secondary:
            canClose && this.lifecycle()
              ? {
                  labelKey: 'purchaseOrders.lifecycle.close',
                  busy,
                  run: () => this.closeOrder(this.lifecycle()?.totalOpenQuantity ?? 0),
                }
              : undefined,
          overflow: canWrite ? overflow(cancel) : overflow(),
        };

      case 'Received':
      case 'FullyReceived':
        return {
          primary: null,
          secondary:
            canClose && this.lifecycle()
              ? {
                  labelKey: 'purchaseOrders.lifecycle.close',
                  busy,
                  run: () => this.closeOrder(this.lifecycle()?.totalOpenQuantity ?? 0),
                }
              : undefined,
          overflow: overflow(),
        };

      default:
        // PendingExternalApproval, Closed and Cancelled are all waiting on something outside this
        // screen. Offering nothing is the honest answer.
        return { primary: null, overflow: overflow() };
    }
  });

  /** Everything the History tab holds, so the tab can carry a count and be hidden when empty. */
  protected readonly historyCount = computed(() => {
    const lc = this.lifecycle();

    if (!lc) {
      return 0;
    }

    return lc.deliverySchedules.length + lc.amendments.length + lc.confirmations.length;
  });

  protected readonly orderTotal = computed(() => {
    const order = this.order();

    if (!order) {
      return 0;
    }

    return order.lines.reduce((sum, line) => sum + (line.unitCost ?? 0) * line.orderedQuantity, 0);
  });

  protected severity(status: PurchaseOrderStatus): TagSeverity {
    return PURCHASE_ORDER_STATUS_SEVERITY[status];
  }

  protected statusLabel(status: PurchaseOrderStatus): string {
    return this.translate.instant(this.statusLabelKeyByValue[status]);
  }

  protected printTitle(order: PurchaseOrder): string {
    return `${this.translate.instant('purchaseOrders.detail.printTitlePrefix')} ${order.number}`;
  }

  protected editOrder(id: string): void {
    this.router.navigate(['/purchase-orders', id, 'edit']);
  }

  protected print(): void {
    window.print();
  }

  protected canReceive(order: PurchaseOrder): boolean {
    return order.status === 'Approved' || order.status === 'PartiallyReceived';
  }

  protected lineRequiresLot(index: number): boolean {
    return !!this.itemForLine(index)?.lotTrackingRequired;
  }

  protected lineRequiresExpiry(index: number): boolean {
    return !!this.itemForLine(index)?.expiryTrackingRequired;
  }

  private itemForLine(index: number): Item | undefined {
    const line = this.remainingLines()[index];
    return line ? this.items().find((item) => item.id === line.itemId) : undefined;
  }

  protected itemHasCartonFactor(index: number): boolean {
    return !!this.itemForLine(index)?.unitsPerCarton;
  }

  protected submit(id: string): void {
    this.actioning.set(true);

    this.purchaseOrderService.submit(id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('purchaseOrders.detail.submittedToast'));
        this.load(id);
      },
      error: () => {
        this.toastService.error(this.translate.instant('purchaseOrders.detail.submitError'));
        this.actioning.set(false);
      },
    });
  }

  protected approve(id: string): void {
    this.actioning.set(true);

    this.purchaseOrderService.approve(id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('purchaseOrders.detail.approvedToast'));
        this.load(id);
      },
      error: () => {
        this.toastService.error(this.translate.instant('purchaseOrders.detail.approveError'));
        this.actioning.set(false);
      },
    });
  }

  protected async cancel(id: string): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('purchaseOrders.detail.cancelConfirmTitle'),
      message: this.translate.instant('purchaseOrders.detail.cancelConfirmMessage'),
      confirmLabel: this.translate.instant('purchaseOrders.detail.cancelConfirmLabel'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.actioning.set(true);

    this.purchaseOrderService.cancel(id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('purchaseOrders.detail.cancelledToast'));
        this.load(id);
      },
      error: () => {
        this.toastService.error(this.translate.instant('purchaseOrders.detail.cancelError'));
        this.actioning.set(false);
      },
    });
  }

  protected receiveGoods(purchaseOrderId: string): void {
    if (this.receiveForm.invalid) {
      return;
    }

    const value = this.receiveForm.getRawValue();
    const remaining = this.remainingLines();

    // Flatten (line, batch) into the server's line list: several batches against one ordered line
    // are separate rows there, summed for the over-receipt check.
    const lines = value.lines.flatMap((line, lineIndex) =>
      line.batches
        .map((batch) => ({
          purchaseOrderLineId: remaining[lineIndex].id,
          quantity: batch.enterInCartons ? null : batch.quantity,
          quantityInCartons: batch.enterInCartons ? batch.quantityInCartons : null,
          bonusQuantity: batch.bonusQuantity || null,
          lotNumber: batch.lotNumber || null,
          expiryDate: batch.expiryDate ? this.toDateOnlyString(batch.expiryDate) : null,
          manufacturingDate: batch.manufacturingDate ? this.toDateOnlyString(batch.manufacturingDate) : null,
          manufacturerId: null,
          countryOfOrigin: batch.countryOfOrigin || null,
          locationId: null,
          unitCost: null,
          lineIndex,
        }))
        .filter((batch) => (batch.quantity ?? 0) > 0 || (batch.quantityInCartons ?? 0) > 0),
    );

    if (lines.length === 0) {
      this.toastService.error(this.translate.instant('purchaseOrders.detail.enterQuantityError'));
      return;
    }

    const seenLots = new Set<string>();

    for (const line of lines) {
      if (this.lineRequiresLot(line.lineIndex) && !line.lotNumber) {
        this.toastService.error(this.translate.instant('purchaseOrders.detail.lotRequiredError'));
        return;
      }

      if (this.lineRequiresExpiry(line.lineIndex) && !line.expiryDate) {
        this.toastService.error(this.translate.instant('purchaseOrders.detail.expiryRequiredError'));
        return;
      }

      if (line.quantityInCartons !== null && !this.itemHasCartonFactor(line.lineIndex)) {
        this.toastService.error(this.translate.instant('purchaseOrders.form.noCartonFactor'));
        return;
      }

      // Catch the duplicate-lot case here so the user sees which row to fix rather than a
      // whole-request rejection from the server.
      if (line.lotNumber) {
        const key = `${line.purchaseOrderLineId}|${line.lotNumber.trim().toUpperCase()}`;

        if (seenLots.has(key)) {
          this.toastService.error(this.translate.instant('goodsReceipts.form.duplicateBatchError'));
          return;
        }

        seenLots.add(key);
      }
    }

    const discrepancies = value.discrepancies
      .filter((discrepancy) => !!discrepancy.description.trim())
      .map((discrepancy) => ({
        type: discrepancy.type,
        description: discrepancy.description.trim(),
        lineIndex: null,
        expectedQuantity: discrepancy.expectedQuantity,
        actualQuantity: discrepancy.actualQuantity,
        damagedQuantity: discrepancy.damagedQuantity,
        recordedTemperatureCelsius: null,
      }));

    this.receiving.set(true);

    // lineIndex is local bookkeeping for the per-line validation above; the server does not take it.
    const requestLines = lines.map((line) => ({
      purchaseOrderLineId: line.purchaseOrderLineId,
      quantity: line.quantity,
      quantityInCartons: line.quantityInCartons,
      bonusQuantity: line.bonusQuantity,
      lotNumber: line.lotNumber,
      expiryDate: line.expiryDate,
      manufacturingDate: line.manufacturingDate,
      manufacturerId: line.manufacturerId,
      countryOfOrigin: line.countryOfOrigin,
      locationId: line.locationId,
      unitCost: line.unitCost,
    }));

    this.goodsReceiptService
      .create(
        {
          purchaseOrderId,
          referenceNumber: value.referenceNumber || null,
          lines: requestLines,
          deliveryNoteNumber: value.deliveryNoteNumber || null,
          invoiceReference: value.invoiceReference || null,
          receivingLocationId: null,
          packageCondition: value.packageCondition,
          packageConditionNote: value.packageConditionNote || null,
          recordedTemperatureCelsius: value.recordedTemperatureCelsius,
          coldChainIntact: value.coldChainIntact,
          notes: value.notes || null,
          discrepancies,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('purchaseOrders.detail.goodsReceiptConfirmedToast'));
          this.receiving.set(false);
          this.load(purchaseOrderId);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('purchaseOrders.detail.confirmReceiptError'));
          this.receiving.set(false);
        },
      });
  }

  private createReceiveLineGroup() {
    return this.formBuilder.nonNullable.group({
      batches: this.formBuilder.array([this.createBatchGroup()]),
    });
  }

  private createBatchGroup() {
    return this.formBuilder.nonNullable.group({
      enterInCartons: [false],
      quantity: [0 as number | null, [Validators.min(0)]],
      quantityInCartons: [null as number | null, [Validators.min(0)]],
      bonusQuantity: [null as number | null, [Validators.min(0)]],
      lotNumber: [''],
      expiryDate: this.formBuilder.control<Date | null>(null),
      manufacturingDate: this.formBuilder.control<Date | null>(null),
      countryOfOrigin: [''],
    });
  }

  private createDiscrepancyGroup() {
    return this.formBuilder.nonNullable.group({
      type: ['ShortQuantity' as ReceiptDiscrepancyType],
      description: ['', [Validators.maxLength(1024)]],
      expectedQuantity: [null as number | null, [Validators.min(0)]],
      actualQuantity: [null as number | null, [Validators.min(0)]],
      damagedQuantity: [null as number | null, [Validators.min(0)]],
    });
  }

  protected batchesFor(lineIndex: number): FormArray {
    return this.receiveLines.at(lineIndex).get('batches') as FormArray;
  }

  protected addBatch(lineIndex: number): void {
    this.batchesFor(lineIndex).push(this.createBatchGroup());
  }

  protected removeBatch(lineIndex: number, batchIndex: number): void {
    this.batchesFor(lineIndex).removeAt(batchIndex);
  }

  /** Total across a line's batches, so the user can see it against the remaining quantity. */
  protected batchTotal(lineIndex: number): number {
    return this.batchesFor(lineIndex).controls.reduce((sum, control) => {
      const batch = control.value as { enterInCartons: boolean; quantity: number | null; quantityInCartons: number | null };
      const unitsPerCarton = this.itemForLine(lineIndex)?.unitsPerCarton ?? 0;

      return sum + (batch.enterInCartons ? (batch.quantityInCartons ?? 0) * unitsPerCarton : (batch.quantity ?? 0));
    }, 0);
  }

  protected get receiveDiscrepancies(): FormArray {
    return this.receiveForm.controls.discrepancies;
  }

  protected addDiscrepancy(): void {
    this.receiveDiscrepancies.push(this.createDiscrepancyGroup());
  }

  protected removeDiscrepancy(index: number): void {
    this.receiveDiscrepancies.removeAt(index);
  }

  protected readonly packageConditionOptions = computed(() =>
    PACKAGE_CONDITIONS.map((value) => ({ value, label: this.translate.instant(`goodsReceipts.packageCondition.${value}`) })),
  );

  protected readonly discrepancyTypeOptions = computed(() =>
    RECEIPT_DISCREPANCY_TYPES.map((value) => ({ value, label: this.translate.instant(`goodsReceipts.discrepancyType.${value}`) })),
  );

  private toDateOnlyString(date: Date): string {
    const year = date.getFullYear();
    const month = String(date.getMonth() + 1).padStart(2, '0');
    const day = String(date.getDate()).padStart(2, '0');
    return `${year}-${month}-${day}`;
  }

  protected sendOrder(): void {
    const id = this.order()?.id;
    if (!id) {
      return;
    }
    this.runLifecycleAction(this.purchaseOrderService.send(id));
  }

  /**
   * Closing an order that still owes quantity requires an explanation, so the operator is prompted
   * for one rather than the close silently failing server-side (spec §34).
   */
  protected async closeOrder(openQuantity: number): Promise<void> {
    const id = this.order()?.id;
    if (!id) {
      return;
    }

    let explanation: string | null = null;

    if (openQuantity > 0) {
      const confirmed = await this.confirmDialogService.confirm({
        title: this.translate.instant('purchaseOrders.lifecycle.closeConfirmTitle'),
        message: this.translate.instant('purchaseOrders.lifecycle.closeConfirmMessage'),
        confirmLabel: this.translate.instant('purchaseOrders.lifecycle.close'),
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }

      explanation = this.translate.instant('purchaseOrders.lifecycle.closeDefaultExplanation');
    }

    this.runLifecycleAction(this.purchaseOrderService.close(id, explanation));
  }

  // ---- Terms, schedules, amendments and confirmations ---------------------------------------------
  //
  // Four endpoints, all tested, none of them reachable: the History tab rendered three tables that
  // could only ever be empty, and the commercial terms shown in the facts strip could only ever be
  // blank, because nothing in the UI could write any of them.

  protected readonly settingTerms = signal(false);
  protected readonly amending = signal(false);
  protected readonly confirming = signal(false);
  protected readonly scheduleTarget = signal<PurchaseOrderLine | null>(null);

  protected readonly termsForm = this.formBuilder.nonNullable.group({
    currency: [''],
    paymentTerms: [''],
    deliveryTerms: [''],
    taxPercent: [null as number | null],
    discountPercent: [null as number | null],
  });

  protected readonly scheduleForm = this.formBuilder.nonNullable.group({
    quantity: [null as number | null, [Validators.required, Validators.min(0.0001)]],
    requestedDate: [null as Date | null, Validators.required],
    note: ['', Validators.maxLength(500)],
  });

  protected readonly amendForm = this.formBuilder.nonNullable.group({
    changeSummary: ['', [Validators.required, Validators.maxLength(2000)]],
    reason: ['', Validators.maxLength(2000)],
    currency: [''],
    paymentTerms: [''],
    deliveryTerms: [''],
    taxPercent: [null as number | null],
    discountPercent: [null as number | null],
  });

  protected readonly confirmationForm = this.formBuilder.nonNullable.group({
    confirmationDate: [null as Date | null, Validators.required],
    supplierReference: [''],
    note: [''],
  });

  /** The supplier's answer per line, kept beside the form because it is a grid rather than fields. */
  protected readonly confirmationLines = signal<
    {
      purchaseOrderLineId: string;
      itemCode: string;
      orderedQuantity: number;
      outcome: SupplierConfirmationOutcome;
      confirmedQuantity: number;
      expectedDeliveryDate: Date | null;
      substituteDescription: string;
    }[]
  >([]);

  protected readonly confirmationOutcomeOptions = computed(() =>
    SUPPLIER_CONFIRMATION_OUTCOMES.map((value) => ({
      value,
      label: this.translate.instant(`purchaseOrders.confirmationOutcome.${value}`),
    })),
  );

  /**
   * Scheduling is the only per-line action, and the domain refuses one on a closed or cancelled
   * order, so the menu is empty there rather than offering a certain failure.
   */
  protected lineActions(line: PurchaseOrderLine): MenuItem[] {
    const order = this.order();
    const schedulable = order !== null && order.status !== 'Closed' && order.status !== 'Cancelled';

    if (!schedulable || !this.permissionService.hasPermission('inventory:purchase-orders:write')) {
      return [];
    }

    return [
      {
        label: this.translate.instant('purchaseOrders.lifecycle.addDeliverySchedule'),
        icon: 'pi pi-calendar-plus',
        command: () => this.startSchedule(line),
      },
    ];
  }

  protected startTerms(): void {
    const lc = this.lifecycle();

    this.termsForm.reset({
      currency: lc?.currency ?? '',
      paymentTerms: lc?.paymentTerms ?? '',
      deliveryTerms: lc?.deliveryTerms ?? '',
      taxPercent: lc?.taxPercent ?? null,
      discountPercent: lc?.discountPercent ?? null,
    });

    this.settingTerms.set(true);
  }

  protected submitTerms(): void {
    const id = this.order()?.id;
    const lc = this.lifecycle();

    if (!id) {
      return;
    }

    const value = this.termsForm.getRawValue();

    this.runLifecycleAction(
      this.purchaseOrderService.setTerms(id, {
        currency: value.currency.trim() || null,
        paymentTerms: value.paymentTerms.trim() || null,
        deliveryTerms: value.deliveryTerms.trim() || null,
        taxPercent: value.taxPercent,
        discountPercent: value.discountPercent,
        // Set unconditionally by the command, so they are echoed back rather than blanked.
        sourceRequisitionId: lc?.sourceRequisitionId ?? null,
        sourceQuotationId: lc?.sourceQuotationId ?? null,
      }),
      () => this.settingTerms.set(false),
    );
  }

  protected startSchedule(line: PurchaseOrderLine): void {
    this.scheduleForm.reset({ quantity: null, requestedDate: new Date(), note: '' });
    this.scheduleTarget.set(line);
  }

  protected submitSchedule(): void {
    const id = this.order()?.id;
    const line = this.scheduleTarget();

    if (!id || !line || this.scheduleForm.invalid) {
      return;
    }

    const value = this.scheduleForm.getRawValue();

    this.runLifecycleAction(
      this.purchaseOrderService.addDeliverySchedule(id, {
        lineId: line.id,
        quantity: Number(value.quantity),
        requestedDate: this.toDateOnlyString(value.requestedDate ?? new Date()),
        note: value.note.trim() || null,
      }),
      () => this.scheduleTarget.set(null),
    );
  }

  protected startAmend(): void {
    this.amendForm.reset({
      changeSummary: '',
      reason: '',
      currency: '',
      paymentTerms: '',
      deliveryTerms: '',
      taxPercent: null,
      discountPercent: null,
    });

    this.amending.set(true);
  }

  protected submitAmend(): void {
    const id = this.order()?.id;

    if (!id || this.amendForm.invalid) {
      return;
    }

    const value = this.amendForm.getRawValue();

    // A blank term means "leave it alone": the domain coalesces a null onto the current value, so
    // sending an empty string instead would erase the term the amendment was not about.
    this.runLifecycleAction(
      this.purchaseOrderService.amend(id, {
        changeSummary: value.changeSummary.trim(),
        reason: value.reason.trim() || null,
        currency: value.currency.trim() || null,
        paymentTerms: value.paymentTerms.trim() || null,
        deliveryTerms: value.deliveryTerms.trim() || null,
        taxPercent: value.taxPercent,
        discountPercent: value.discountPercent,
      }),
      () => this.amending.set(false),
    );
  }

  protected startConfirmation(): void {
    const order = this.order();

    if (!order) {
      return;
    }

    this.confirmationForm.reset({ confirmationDate: new Date(), supplierReference: '', note: '' });

    // Confirmed in full is the common answer, so that is what the grid opens on.
    this.confirmationLines.set(
      order.lines.map((line) => ({
        purchaseOrderLineId: line.id,
        itemCode: line.itemCode,
        orderedQuantity: line.orderedQuantity,
        outcome: 'Confirmed' as SupplierConfirmationOutcome,
        confirmedQuantity: line.orderedQuantity,
        expectedDeliveryDate: null,
        substituteDescription: '',
      })),
    );

    this.confirming.set(true);
  }

  protected updateConfirmationLine(
    lineId: string,
    patch: Partial<{
      outcome: SupplierConfirmationOutcome;
      confirmedQuantity: number;
      expectedDeliveryDate: Date | null;
      substituteDescription: string;
    }>,
  ): void {
    this.confirmationLines.update((lines) =>
      lines.map((line) => {
        if (line.purchaseOrderLineId !== lineId) {
          return line;
        }

        const next = { ...line, ...patch };

        // An unavailable line is confirmed for nothing; leaving the ordered quantity there would
        // record the opposite of what the supplier said.
        return patch.outcome === 'Unavailable' ? { ...next, confirmedQuantity: 0 } : next;
      }),
    );
  }

  protected submitConfirmation(): void {
    const id = this.order()?.id;

    if (!id || this.confirmationForm.invalid) {
      return;
    }

    const value = this.confirmationForm.getRawValue();

    this.lifecycleActing.set(true);

    this.purchaseOrderService
      .recordConfirmation(
        id,
        {
          confirmationDate: this.toDateOnlyString(value.confirmationDate ?? new Date()),
          supplierReference: value.supplierReference.trim() || null,
          note: value.note.trim() || null,
          lines: this.confirmationLines().map((line) => ({
            purchaseOrderLineId: line.purchaseOrderLineId,
            outcome: line.outcome,
            confirmedQuantity: Number(line.confirmedQuantity),
            expectedDeliveryDate: line.expectedDeliveryDate ? this.toDateOnlyString(line.expectedDeliveryDate) : null,
            substituteDescription: line.substituteDescription.trim() || null,
            note: null,
          })),
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('purchaseOrders.lifecycle.actionSuccess'));
          this.lifecycleActing.set(false);
          this.confirming.set(false);
          this.load(id);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(
            error.error?.detail ?? this.translate.instant('purchaseOrders.lifecycle.actionError'),
          );
          this.lifecycleActing.set(false);
        },
      });
  }

  private runLifecycleAction(call: Observable<void>, onSuccess?: () => void): void {
    const id = this.order()?.id;
    if (!id) {
      return;
    }

    this.lifecycleActing.set(true);
    call.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('purchaseOrders.lifecycle.actionSuccess'));
        this.lifecycleActing.set(false);
        onSuccess?.();
        this.load(id);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(
          error.error?.detail ?? this.translate.instant('purchaseOrders.lifecycle.actionError'),
        );
        this.lifecycleActing.set(false);
      },
    });
  }

  private load(id: string): void {
    this.actioning.set(false);

    this.purchaseOrderService.getById(id).subscribe({
      next: (order) => {
        this.order.set(order);
        this.rebuildReceiveForm(order);
      },
      error: () => this.toastService.error(this.translate.instant('purchaseOrders.form.loadError')),
    });

    this.purchaseOrderService.getLifecycle(id).subscribe({
      next: (lifecycle) => this.lifecycle.set(lifecycle),
      error: () => this.lifecycle.set(null),
    });
  }

  private rebuildReceiveForm(order: PurchaseOrder): void {
    this.receiveForm.controls.referenceNumber.reset('');
    this.receiveForm.controls.deliveryNoteNumber.reset('');
    this.receiveForm.controls.invoiceReference.reset('');
    this.receiveForm.controls.packageCondition.reset('Intact');
    this.receiveForm.controls.packageConditionNote.reset('');
    this.receiveForm.controls.recordedTemperatureCelsius.reset(null);
    this.receiveForm.controls.coldChainIntact.reset(null);
    this.receiveForm.controls.notes.reset('');
    this.receiveDiscrepancies.clear();

    const remaining = order.lines.filter(
      (line: PurchaseOrderLine) => line.receivedQuantity < line.orderedQuantity + (line.bonusQuantity ?? 0),
    );

    this.receiveLines.clear();
    remaining.forEach(() => this.receiveLines.push(this.createReceiveLineGroup()));
  }
}
