import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  DataTableCellDirective, DataTableComponent, LocalizedNamePipe, PermissionService, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { DatePickerModule } from 'primeng/datepicker';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { TagModule } from 'primeng/tag';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import {
  InvoiceMatchStatus, MatchingWorklistItem, PurchaseInvoiceReference, ThreeWayMatch, ThreeWayMatchLine,
} from './invoice-matching.models';
import { InvoiceMatchingService } from './invoice-matching.service';

type TagSeverity = 'success' | 'info' | 'warn' | 'danger' | 'secondary';

const MATCH_SEVERITY: Record<InvoiceMatchStatus, TagSeverity> = {
  Unmatched: 'secondary',
  Matched: 'success',
  VarianceQuantity: 'warn',
  VariancePrice: 'warn',
  VarianceBoth: 'danger',
};

@Component({
  selector: 'his-inventory-invoice-matching-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    FormsModule,
    ReactiveFormsModule,
    RouterLink,
    InventoryPageComponent,
    InventoryFormDialogComponent,
    DecimalPipe,
    ButtonModule,
    CardModule,
    CheckboxModule,
    DataTableCellDirective,
    DataTableComponent,
    DatePickerModule,
    InputTextModule,
    MessageModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  // DecimalPipe and LocalizedNamePipe are also used from the columns' cell callbacks (not only the template).
  providers: [DecimalPipe, LocalizedNamePipe],
  template: `
    <his-inventory-page [title]="'nav.invoiceMatching' | translate"
      [subtitle]="'invoiceMatching.subtitle' | translate"
    >

        <div class="invoice-matching__filters">
          <label class="inventory-checkbox" for="matching-variance-only">
            <p-checkbox
              inputId="matching-variance-only"
              [binary]="true"
              [ngModel]="varianceOnly()"
              (ngModelChange)="onVarianceOnlyChange($event)"
            />
            {{ 'invoiceMatching.varianceOnly' | translate }}
          </label>
        </div>

        <gl-data-table
          [items]="worklist()"
          [columns]="worklistColumns()"
          [loading]="loading()"
          [lazy]="false"
          [rowKey]="'purchaseOrderId'"
        >
          <ng-template glCell="purchaseOrder" let-row>
            <a [routerLink]="['/purchase-orders', row.purchaseOrderId]">{{ row.purchaseOrderNumber }}</a>
            @if (row.hasVariance) {
              <p-tag severity="danger" [value]="'invoiceMatching.variance' | translate" />
            }
          </ng-template>
          <ng-template glCell="actions" let-row>
            <p-button
              [text]="true"
              [loading]="openingId() === row.purchaseOrderId"
              [label]="'invoiceMatching.viewMatch' | translate"
              (onClick)="openMatch(row)"
            />
            @if (permissionService.hasPermission('inventory:invoice-matching:write')) {
              <p-button
                [text]="true"
                [label]="'invoiceMatching.captureInvoice' | translate"
                (onClick)="openCapture(row)"
              />
            }
          </ng-template>
        </gl-data-table>
      </his-inventory-page>

      <his-inventory-form-dialog
        [visible]="!!match()"
        (visibleChange)="onMatchDialogVisibleChange($event)"
        size="wide"
        [readonly]="true"
        [header]="'invoiceMatching.matchDialogTitle' | translate"
      >
        @if (match(); as match) {
          <div class="invoice-matching__match">
            @if (match.hasVariance) {
              <p-message severity="error" [closable]="false">
                {{ 'invoiceMatching.varianceNotice' | translate }}
              </p-message>
            }

            <dl class="invoice-matching__totals">
              <dt>{{ 'invoiceMatching.ordered' | translate }}</dt>
              <dd>{{ match.totalOrderedQuantity | number: '1.0-4' }} / {{ match.totalOrderedAmount | number: '1.2-2' }}</dd>

              <dt>{{ 'invoiceMatching.received' | translate }}</dt>
              <dd>{{ match.totalReceivedQuantity | number: '1.0-4' }}</dd>

              <dt>{{ 'invoiceMatching.accepted' | translate }}</dt>
              <dd>{{ match.totalAcceptedQuantity | number: '1.0-4' }} / {{ match.totalAcceptedAmount | number: '1.2-2' }}</dd>

              <dt>{{ 'invoiceMatching.invoiced' | translate }}</dt>
              <dd>{{ match.totalInvoicedQuantity | number: '1.0-4' }} / {{ match.totalInvoicedAmount | number: '1.2-2' }}</dd>

              <dt>{{ 'invoiceMatching.variance' | translate }}</dt>
              <dd>{{ match.quantityVariance | number: '1.0-4' }} / {{ match.amountVariance | number: '1.2-2' }}</dd>
            </dl>

            <h3>{{ 'invoiceMatching.byItem' | translate }}</h3>
            <gl-data-table [items]="match.lines" [columns]="matchLineColumns()" [lazy]="false" [rowKey]="'itemId'">
              <ng-template glCell="item" let-line>
                {{ line.itemCode }} — {{ line.itemName | localizedName: line.itemArabicName }}
              </ng-template>
            </gl-data-table>

            <h3>{{ 'invoiceMatching.invoices' | translate }}</h3>
            @if (match.invoices.length === 0) {
              <p>{{ 'invoiceMatching.noInvoices' | translate }}</p>
            } @else {
              <gl-data-table [items]="match.invoices" [columns]="matchInvoiceColumns()" [lazy]="false" [rowKey]="'id'">
                <ng-template glCell="status" let-invoice>
                  <p-tag
                    [severity]="matchSeverity(invoice.matchStatus)"
                    [value]="'invoiceMatching.status.' + invoice.matchStatus | translate"
                  />
                </ng-template>
              </gl-data-table>
            }
          </div>
        }
      </his-inventory-form-dialog>

      <his-inventory-form-dialog
        [visible]="!!capturing()"
        (visibleChange)="onCaptureDialogVisibleChange($event)"
        [header]="'invoiceMatching.captureDialogTitle' | translate"
        [saving]="submitting()"
        [submitDisabled]="captureForm.invalid"
        [submitLabel]="'invoiceMatching.captureInvoice' | translate"
        (submitted)="submitCapture()"
        (cancelled)="closeCaptureDialog()"
      >
        @if (capturing(); as row) {
          <div [formGroup]="captureForm" class="invoice-matching__form">
            <p class="invoice-matching__capture-target">{{ row.purchaseOrderNumber }}</p>

            <label class="inventory-field" for="invoice-number">
              {{ 'invoiceMatching.invoiceNumber' | translate }}
              <input id="invoice-number" pInputText formControlName="supplierInvoiceNumber" />
            </label>

            <label class="inventory-field" for="invoice-date">
              {{ 'invoiceMatching.invoiceDate' | translate }}
              <p-datepicker inputId="invoice-date" formControlName="invoiceDate" dateFormat="yy-mm-dd" />
            </label>

            <label class="inventory-field" for="invoice-quantity">
              {{ 'common.quantity' | translate }}
              <input id="invoice-quantity" pInputText type="number" min="0" formControlName="invoicedQuantity" />
            </label>

            <label class="inventory-field" for="invoice-amount">
              {{ 'invoiceMatching.amount' | translate }}
              <input id="invoice-amount" pInputText type="number" min="0" formControlName="invoicedAmount" />
            </label>

            <label class="inventory-field" for="invoice-qty-tolerance">
              {{ 'invoiceMatching.quantityTolerance' | translate }}
              <input
                id="invoice-qty-tolerance"
                pInputText
                type="number"
                min="0"
                max="1"
                step="0.01"
                formControlName="quantityTolerance"
              />
            </label>

            <label class="inventory-field" for="invoice-price-tolerance">
              {{ 'invoiceMatching.priceTolerance' | translate }}
              <input
                id="invoice-price-tolerance"
                pInputText
                type="number"
                min="0"
                max="1"
                step="0.01"
                formControlName="priceTolerance"
              />
            </label>
          </div>
        }
      </his-inventory-form-dialog>
      `,
  styleUrl: './invoice-matching.page.scss',
})
export class InvoiceMatchingPage {
  private readonly matchingService = inject(InvoiceMatchingService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly decimalPipe = inject(DecimalPipe);
  private readonly localizedName = inject(LocalizedNamePipe);
  protected readonly permissionService = inject(PermissionService);

  protected readonly worklistColumns = computed<DataTableColumn<MatchingWorklistItem>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'purchaseOrder', header: this.translate.instant('goodsReceipts.list.purchaseOrder'), alwaysVisible: true },
      {
        key: 'supplier',
        header: this.translate.instant('common.supplier'),
        cell: (row) => this.localizedName.transform(row.supplierName, row.supplierArabicName),
      },
      { key: 'readyReceiptCount', header: this.translate.instant('invoiceMatching.readyReceipts') },
      {
        key: 'acceptedQuantity',
        header: this.translate.instant('invoiceMatching.accepted'),
        cell: (row) => this.decimalPipe.transform(row.acceptedQuantity, '1.0-4') ?? '',
      },
      {
        key: 'invoicedQuantity',
        header: this.translate.instant('invoiceMatching.invoiced'),
        cell: (row) => this.decimalPipe.transform(row.invoicedQuantity, '1.0-4') ?? '',
      },
      { key: 'invoiceCount', header: this.translate.instant('invoiceMatching.invoices') },
      { key: 'actions', header: '', exportable: false },
    ];
  });

  protected readonly matchLineColumns = computed<DataTableColumn<ThreeWayMatchLine>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'item', header: this.translate.instant('common.item'), alwaysVisible: true },
      {
        key: 'orderedQuantity',
        header: this.translate.instant('invoiceMatching.ordered'),
        cell: (row) => this.decimalPipe.transform(row.orderedQuantity, '1.0-4') ?? '',
      },
      {
        key: 'receivedQuantity',
        header: this.translate.instant('invoiceMatching.received'),
        cell: (row) => this.decimalPipe.transform(row.receivedQuantity, '1.0-4') ?? '',
      },
      {
        key: 'acceptedQuantity',
        header: this.translate.instant('invoiceMatching.accepted'),
        cell: (row) => this.decimalPipe.transform(row.acceptedQuantity, '1.0-4') ?? '',
      },
      {
        key: 'quantityVariance',
        header: this.translate.instant('invoiceMatching.variance'),
        cell: (row) => this.decimalPipe.transform(row.quantityVariance, '1.0-4') ?? '',
      },
    ];
  });

  protected readonly matchInvoiceColumns = computed<DataTableColumn<PurchaseInvoiceReference>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'supplierInvoiceNumber', header: this.translate.instant('invoiceMatching.invoiceNumber'), alwaysVisible: true },
      { key: 'invoiceDate', header: this.translate.instant('invoiceMatching.invoiceDate') },
      {
        key: 'invoicedQuantity',
        header: this.translate.instant('common.quantity'),
        cell: (row) => this.decimalPipe.transform(row.invoicedQuantity, '1.0-4') ?? '',
      },
      {
        key: 'invoicedAmount',
        header: this.translate.instant('invoiceMatching.amount'),
        cell: (row) => this.decimalPipe.transform(row.invoicedAmount, '1.2-2') ?? '',
      },
      { key: 'status', header: this.translate.instant('common.status') },
    ];
  });

  protected readonly worklist = signal<MatchingWorklistItem[]>([]);
  protected readonly loading = signal(false);
  protected readonly varianceOnly = signal(false);
  protected readonly openingId = signal<string | null>(null);
  protected readonly submitting = signal(false);
  protected readonly match = signal<ThreeWayMatch | null>(null);
  protected readonly capturing = signal<MatchingWorklistItem | null>(null);

  protected readonly captureForm = this.formBuilder.nonNullable.group({
    supplierInvoiceNumber: ['', [Validators.required, Validators.maxLength(64)]],
    invoiceDate: this.formBuilder.control<Date | null>(new Date(), [Validators.required]),
    invoicedQuantity: [0 as number | null, [Validators.required, Validators.min(0.0001)]],
    invoicedAmount: [0 as number | null, [Validators.required, Validators.min(0)]],
    quantityTolerance: [0 as number | null, [Validators.min(0), Validators.max(1)]],
    priceTolerance: [0 as number | null, [Validators.min(0), Validators.max(1)]],
  });

  constructor() {
    this.load();
  }

  protected matchSeverity(status: InvoiceMatchStatus): TagSeverity {
    return MATCH_SEVERITY[status];
  }

  protected onVarianceOnlyChange(value: boolean): void {
    this.varianceOnly.set(value);
    this.load();
  }

  protected openMatch(row: MatchingWorklistItem): void {
    this.openingId.set(row.purchaseOrderId);

    this.matchingService.getMatch(row.purchaseOrderId).subscribe({
      next: (match) => {
        this.match.set(match);
        this.openingId.set(null);
      },
      error: () => {
        this.toastService.error(this.translate.instant('invoiceMatching.matchLoadError'));
        this.openingId.set(null);
      },
    });
  }

  protected onMatchDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.match.set(null);
    }
  }

  protected openCapture(row: MatchingWorklistItem): void {
    this.captureForm.reset({
      supplierInvoiceNumber: '',
      invoiceDate: new Date(),
      // Pre-fill with what was accepted: the common case is an invoice that agrees, and any
      // difference is then a deliberate edit rather than a typo.
      invoicedQuantity: row.acceptedQuantity,
      invoicedAmount: 0,
      quantityTolerance: 0,
      priceTolerance: 0,
    });
    this.capturing.set(row);
  }

  protected closeCaptureDialog(): void {
    this.capturing.set(null);
  }

  protected onCaptureDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeCaptureDialog();
    }
  }

  protected submitCapture(): void {
    // The frame's submit sits outside the @if that names the row, so the row is read here.
    const row = this.capturing();

    if (!row || this.captureForm.invalid) {
      return;
    }

    const value = this.captureForm.getRawValue();

    if (!value.invoiceDate) {
      return;
    }

    this.submitting.set(true);

    this.matchingService
      .captureInvoice(
        {
          purchaseOrderId: row.purchaseOrderId,
          supplierInvoiceNumber: value.supplierInvoiceNumber,
          invoiceDate: this.toDateOnlyString(value.invoiceDate),
          invoicedQuantity: value.invoicedQuantity ?? 0,
          invoicedAmount: value.invoicedAmount ?? 0,
          goodsReceiptId: null,
          currency: null,
          quantityTolerance: value.quantityTolerance ?? 0,
          priceTolerance: value.priceTolerance ?? 0,
          notes: null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('invoiceMatching.capturedToast'));
          this.submitting.set(false);
          this.closeCaptureDialog();
          this.load();
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('invoiceMatching.captureError'));
          this.submitting.set(false);
        },
      });
  }

  private toDateOnlyString(date: Date): string {
    const month = `${date.getMonth() + 1}`.padStart(2, '0');
    const day = `${date.getDate()}`.padStart(2, '0');

    return `${date.getFullYear()}-${month}-${day}`;
  }

  private load(): void {
    this.loading.set(true);

    this.matchingService.worklist(this.varianceOnly()).subscribe({
      next: (rows) => {
        this.worklist.set(rows);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('invoiceMatching.loadError'));
        this.loading.set(false);
      },
    });
  }
}
