import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ConfirmDialogService, LocalizedNamePipe, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { SkeletonModule } from 'primeng/skeleton';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryDetailPageComponent } from '../shared/inventory-detail-page.component';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { gs1CheckDigit } from '../items/gtin.validator';
import { PurchaseOrder } from '../purchase-orders/purchase-order.models';
import { PurchaseOrderService } from '../purchase-orders/purchase-order.service';
import { Asn, AsnStatus } from './asn.models';
import { AsnService } from './asn.service';
import { asnStatusSeverity, toDateOnly } from './asn.shared';

@Component({
  selector: 'his-inventory-asn-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ReactiveFormsModule,
    RouterLink,
    InventoryPageComponent,
    InventoryDetailPageComponent,
    InventoryFormDialogComponent,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    DatePickerModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    SkeletonModule,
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
          <p-skeleton height="16rem" />
        </div>
      } @else if (asn(); as asn) {
        <his-inventory-detail-page [title]="asn.number" backLink="/asns" [backLabel]="'nav.asns' | translate">
          <span detail-subtitle>
            <a [routerLink]="['/purchase-orders', asn.purchaseOrderId]">{{ asn.purchaseOrderNumber }}</a>
            &middot; {{ asn.supplierName }}
          </span>

          <p-tag detail-status [severity]="statusSeverity(asn.status)" [value]="'asns.statusValue.' + asn.status | translate" />

          <!-- The one next step per status is the filled primary; the destructive one is outlined.
               Draft: Announce. Announced: Receive (Cancel outlined). Received / Cancelled: nothing. -->
          <div detail-actions class="asn-detail__actions">
            @if (asn.status === 'Draft' && permissionService.hasPermission('inventory:asn:write')) {
              <p-button
                severity="danger"
                [outlined]="true"
                [label]="'common.cancel' | translate"
                (onClick)="cancel(asn)"
              />
              <p-button
                icon="pi pi-send"
                [loading]="acting()"
                [disabled]="asn.lines.length === 0"
                [label]="'asns.announce' | translate"
                (onClick)="announce(asn)"
              />
            }
            @if (asn.status === 'Announced') {
              @if (permissionService.hasPermission('inventory:asn:write')) {
                <p-button
                  severity="danger"
                  [outlined]="true"
                  [label]="'common.cancel' | translate"
                  (onClick)="cancel(asn)"
                />
              }
              @if (permissionService.hasPermission('inventory:asn:receive')) {
                <p-button icon="pi pi-inbox" [label]="'asns.receive' | translate" (onClick)="openReceive()" />
              }
            }
            @if (asn.status === 'Received' && asn.goodsReceiptId) {
              <p-button
                severity="secondary"
                [text]="true"
                icon="pi pi-external-link"
                [label]="'asns.openReceipt' | translate"
                [routerLink]="['/goods-receipts', asn.goodsReceiptId]"
              />
            }
          </div>

          <ng-container detail-facts>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'common.warehouse' | translate }}</span>
              <span class="inventory-facts__value">{{ asn.warehouseName }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'asns.expectedArrival' | translate }}</span>
              <span class="inventory-facts__value">{{ asn.expectedArrivalDate }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'asns.carrierReference' | translate }}</span>
              <span class="inventory-facts__value">{{ asn.carrierReference || '&mdash;' }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'asns.supplierReference' | translate }}</span>
              <span class="inventory-facts__value">{{ asn.supplierReference || '&mdash;' }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'asns.announcedAt' | translate }}</span>
              <span class="inventory-facts__value">{{ asn.announcedAt ? (asn.announcedAt | date: 'medium') : '&mdash;' }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'asns.announcedQuantity' | translate }}</span>
              <span class="inventory-facts__value">{{ totalAnnounced() | number: '1.0-4' }}</span>
            </div>
          </ng-container>

          <ng-container detail-banners>
            @if (asn.status === 'Draft' && asn.lines.length === 0) {
              <p-message severity="info" [closable]="false">{{ 'asns.noLinesNotice' | translate }}</p-message>
            }
            @if (asn.status === 'Announced') {
              <p-message severity="info" [closable]="false">{{ 'asns.announcedNotice' | translate }}</p-message>
            }
            @if (asn.notes) {
              <p-message severity="secondary" [closable]="false">{{ asn.notes }}</p-message>
            }
          </ng-container>

          <div class="asn-detail__lines-header">
            <h2 class="inventory-section-title">{{ 'asns.lines' | translate }}</h2>
            @if (asn.status === 'Draft' && permissionService.hasPermission('inventory:asn:write')) {
              <p-button icon="pi pi-plus" [text]="true" [label]="'asns.addLine' | translate" (onClick)="openAddLine()" />
            }
          </div>

          <p-table [value]="asn.lines" dataKey="id" styleClass="inventory-table">
            <ng-template #header>
              <tr>
                <th>{{ 'common.item' | translate }}</th>
                <th class="inventory-numeric">{{ 'asns.announcedQuantity' | translate }}</th>
                <th>{{ 'asns.sscc' | translate }}</th>
                <th>{{ 'expiringStock.lotNumber' | translate }}</th>
                <th>{{ 'expiringStock.expiryDate' | translate }}</th>
                @if (asn.status === 'Draft') {
                  <th></th>
                }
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
                <td class="inventory-numeric">{{ line.announcedQuantity | number: '1.0-4' }}</td>
                <td class="asn-detail__sscc">{{ line.sscc || '&mdash;' }}</td>
                <td class="inventory-identifier">{{ line.lotNumber || '&mdash;' }}</td>
                <td>{{ line.expiryDate || '&mdash;' }}</td>
                @if (asn.status === 'Draft') {
                  <td class="asn-detail__row-actions">
                    @if (permissionService.hasPermission('inventory:asn:write')) {
                      <p-button severity="danger" [text]="true" icon="pi pi-trash" (onClick)="removeLine(asn, line.id)" />
                    }
                  </td>
                }
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="6">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-truck" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">{{ 'asns.noLinesTitle' | translate }}</p>
                    <p class="inventory-empty__subtitle">{{ 'asns.noLinesSubtitle' | translate }}</p>
                  </div>
                </td>
              </tr>
            </ng-template>
          </p-table>
        </his-inventory-detail-page>
      } @else {
        <p-message severity="error" [closable]="false">{{ 'asns.loadError' | translate }}</p-message>
      }
    </his-inventory-page>

    <!-- Add a line: the purchase-order line is picked from the order (identifier, never typed), and
         the SSCC is validated to the GS1 check digit before it is sent, for the same reason the
         backend refuses it -- a pallet label that will not scan is cheaper to catch here. -->
    <his-inventory-form-dialog
      [(visible)]="addingLine"
      [header]="'asns.addLine' | translate"
      [saving]="acting()"
      [submitDisabled]="lineForm.invalid"
      [error]="lineError()"
      (submitted)="submitLine()"
    >
      <div [formGroup]="lineForm" class="asn-detail__form">
        <label class="inventory-field" for="asn-line-po-line">
          {{ 'asns.orderLine' | translate }} <span aria-hidden="true">*</span>
          <p-select
            inputId="asn-line-po-line"
            formControlName="purchaseOrderLineId"
            [options]="orderLineOptions()"
            optionLabel="label"
            optionValue="value"
            [filter]="true"
            filterBy="label"
            [placeholder]="'asns.orderLinePlaceholder' | translate"
          />
        </label>

        <div class="inventory-control-grid">
          <label class="inventory-field" for="asn-line-qty">
            {{ 'asns.announcedQuantity' | translate }} <span aria-hidden="true">*</span>
            <input id="asn-line-qty" pInputText type="number" min="0.0001" step="0.0001" formControlName="announcedQuantity" />
          </label>
          <label class="inventory-field" for="asn-line-sscc">
            {{ 'asns.sscc' | translate }}
            <input id="asn-line-sscc" pInputText inputmode="numeric" formControlName="sscc" [placeholder]="'asns.ssccPlaceholder' | translate" />
            @if (lineForm.controls.sscc.touched && lineForm.controls.sscc.hasError('sscc')) {
              <small class="asn-detail__error">{{ 'asns.ssccInvalid' | translate }}</small>
            }
          </label>
        </div>

        <div class="inventory-control-grid">
          <label class="inventory-field" for="asn-line-lot">
            {{ 'expiringStock.lotNumber' | translate }}
            <input id="asn-line-lot" pInputText formControlName="lotNumber" />
          </label>
          <label class="inventory-field" for="asn-line-expiry">
            {{ 'expiringStock.expiryDate' | translate }}
            <p-datepicker inputId="asn-line-expiry" formControlName="expiryDate" dateFormat="yy-mm-dd" [showIcon]="true" [showClear]="true" />
          </label>
        </div>
      </div>
    </his-inventory-form-dialog>

    <!-- Receive: the receipt is built from the announced lines; what the dock adds is the paperwork. -->
    <his-inventory-form-dialog
      [(visible)]="receiving"
      [header]="'asns.receive' | translate"
      [saving]="acting()"
      [error]="receiveError()"
      [submitLabel]="'asns.receiveConfirm' | translate"
      (submitted)="submitReceive()"
    >
      <div [formGroup]="receiveForm" class="asn-detail__form">
        <p class="asn-detail__hint">{{ 'asns.receiveHint' | translate }}</p>

        <label class="inventory-field" for="asn-receive-dn">
          {{ 'goodsReceipts.form.deliveryNoteNumber' | translate }}
          <input id="asn-receive-dn" pInputText formControlName="deliveryNoteNumber" />
        </label>

        <label class="inventory-field" for="asn-receive-notes">
          {{ 'common.notes' | translate }}
          <input id="asn-receive-notes" pInputText formControlName="notes" [placeholder]="'common.notesPlaceholder' | translate" />
        </label>
      </div>
    </his-inventory-form-dialog>
  `,
  styleUrl: './asn-detail.page.scss',
})
export class AsnDetailPage {
  private readonly asnService = inject(AsnService);
  private readonly purchaseOrderService = inject(PurchaseOrderService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly permissionService = inject(PermissionService);

  protected readonly asn = signal<Asn | null>(null);
  protected readonly purchaseOrder = signal<PurchaseOrder | null>(null);
  protected readonly loading = signal(true);
  protected readonly acting = signal(false);

  protected readonly addingLine = signal(false);
  protected readonly lineError = signal<string | null>(null);
  protected readonly receiving = signal(false);
  protected readonly receiveError = signal<string | null>(null);

  protected readonly totalAnnounced = computed(() => (this.asn()?.lines ?? []).reduce((sum, l) => sum + l.announcedQuantity, 0));

  protected readonly lineForm = this.formBuilder.nonNullable.group({
    purchaseOrderLineId: ['', [Validators.required]],
    announcedQuantity: [1 as number | null, [Validators.required, Validators.min(0.0001)]],
    sscc: ['', [ssccValidator]],
    lotNumber: ['', [Validators.maxLength(64)]],
    expiryDate: [null as Date | null],
  });

  protected readonly receiveForm = this.formBuilder.nonNullable.group({
    deliveryNoteNumber: ['', [Validators.maxLength(64)]],
    notes: ['', [Validators.maxLength(1000)]],
  });

  /** The order's lines, labelled with what is still outstanding so the sender does not announce more than is owed. */
  protected readonly orderLineOptions = computed(() =>
    (this.purchaseOrder()?.lines ?? []).map((line) => ({
      value: line.id,
      label: `${line.itemCode} — ${this.translate.instant('asns.outstanding')}: ${line.orderedQuantity + (line.bonusQuantity ?? 0) - line.receivedQuantity}`,
    })),
  );

  private readonly id = this.route.snapshot.paramMap.get('id') ?? '';

  constructor() {
    this.load();
  }

  private load(): void {
    this.loading.set(true);

    this.asnService.getById(this.id).subscribe({
      next: (asn) => {
        this.asn.set(asn);
        this.loading.set(false);

        if (asn.status === 'Draft' && !this.purchaseOrder()) {
          this.purchaseOrderService.getById(asn.purchaseOrderId).subscribe((po) => this.purchaseOrder.set(po));
        }
      },
      error: () => {
        this.asn.set(null);
        this.loading.set(false);
      },
    });
  }

  protected statusSeverity(status: AsnStatus) {
    return asnStatusSeverity(status);
  }

  // ---- Lines ----------------------------------------------------------------------------------

  protected openAddLine(): void {
    this.lineForm.reset({ purchaseOrderLineId: '', announcedQuantity: 1, sscc: '', lotNumber: '', expiryDate: null });
    this.lineError.set(null);
    this.addingLine.set(true);
  }

  protected submitLine(): void {
    if (this.lineForm.invalid) {
      return;
    }

    const value = this.lineForm.getRawValue();
    this.acting.set(true);
    this.lineError.set(null);

    this.asnService
      .addLine(
        {
          id: this.id,
          purchaseOrderLineId: value.purchaseOrderLineId,
          announcedQuantity: value.announcedQuantity ?? 0,
          sscc: value.sscc.trim() || null,
          lotNumber: value.lotNumber.trim() || null,
          expiryDate: value.expiryDate ? toDateOnly(value.expiryDate) : null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.acting.set(false);
          this.addingLine.set(false);
          this.load();
        },
        error: (error: { error?: { detail?: string } }) => {
          this.acting.set(false);
          this.lineError.set(error.error?.detail ?? this.translate.instant('asns.lineError'));
        },
      });
  }

  protected removeLine(asn: Asn, lineId: string): void {
    this.asnService.removeLine(asn.id, lineId).subscribe({
      next: () => this.load(),
      error: (error: { error?: { detail?: string } }) =>
        this.toastService.error(error.error?.detail ?? this.translate.instant('asns.lineError')),
    });
  }

  // ---- Lifecycle ------------------------------------------------------------------------------

  protected announce(asn: Asn): void {
    this.acting.set(true);

    this.asnService.announce(asn.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.acting.set(false);
        this.toastService.success(this.translate.instant('asns.announced'));
        this.load();
      },
      error: (error: { error?: { detail?: string } }) => {
        this.acting.set(false);
        this.toastService.error(error.error?.detail ?? this.translate.instant('asns.announceError'));
      },
    });
  }

  protected async cancel(asn: Asn): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('asns.cancelTitle'),
      message: this.translate.instant('asns.cancelMessage', { number: asn.number }),
      confirmLabel: this.translate.instant('asns.cancelConfirm'),
    });

    if (!confirmed) {
      return;
    }

    this.asnService.cancel(asn.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('asns.cancelled'));
        this.load();
      },
      error: (error: { error?: { detail?: string } }) =>
        this.toastService.error(error.error?.detail ?? this.translate.instant('asns.cancelError')),
    });
  }

  protected openReceive(): void {
    this.receiveForm.reset({ deliveryNoteNumber: this.asn()?.supplierReference ?? '', notes: '' });
    this.receiveError.set(null);
    this.receiving.set(true);
  }

  protected submitReceive(): void {
    const value = this.receiveForm.getRawValue();
    this.acting.set(true);
    this.receiveError.set(null);

    this.asnService
      .receive(
        { id: this.id, deliveryNoteNumber: value.deliveryNoteNumber.trim() || null, notes: value.notes.trim() || null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: ({ id }) => {
          this.acting.set(false);
          this.receiving.set(false);
          this.toastService.success(this.translate.instant('asns.received'));
          this.router.navigate(['/goods-receipts', id]);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.acting.set(false);
          this.receiveError.set(error.error?.detail ?? this.translate.instant('asns.receiveError'));
        },
      });
  }
}

/** Empty is allowed; a value has to be an 18-digit GS1 key with a valid check digit -- the backend refuses anything else. */
function ssccValidator(control: { value: string | null }): { sscc: true } | null {
  const value = (control.value ?? '').trim();

  if (!value) {
    return null;
  }

  if (!/^\d{18}$/.test(value)) {
    return { sscc: true };
  }

  return gs1CheckDigit(value.slice(0, -1)) === Number(value[value.length - 1]) ? null : { sscc: true };
}
