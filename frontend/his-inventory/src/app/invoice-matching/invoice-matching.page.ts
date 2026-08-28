import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, LocalizedNamePipe, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { DatePickerModule } from 'primeng/datepicker';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { InvoiceMatchStatus, MatchingWorklistItem, ThreeWayMatch } from './invoice-matching.models';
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
    AppShellLayoutComponent,
    FormsModule,
    ReactiveFormsModule,
    RouterLink,
    InventoryNavComponent,
    DecimalPipe,
    ButtonModule,
    CardModule,
    CheckboxModule,
    DatePickerModule,
    DialogModule,
    InputTextModule,
    MessageModule,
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

      <div class="invoice-matching">
        <header class="invoice-matching__header">
          <div>
            <h1>{{ 'nav.invoiceMatching' | translate }}</h1>
            <p class="invoice-matching__subtitle">{{ 'invoiceMatching.subtitle' | translate }}</p>
          </div>
        </header>

        <div class="invoice-matching__filters">
          <label class="invoice-matching__toggle" for="matching-variance-only">
            <p-checkbox
              inputId="matching-variance-only"
              [binary]="true"
              [ngModel]="varianceOnly()"
              (ngModelChange)="onVarianceOnlyChange($event)"
            />
            {{ 'invoiceMatching.varianceOnly' | translate }}
          </label>
        </div>

        <div class="invoice-matching__card">
          <p-table [value]="worklist()" [loading]="loading()" dataKey="purchaseOrderId" styleClass="inventory-table">
            <ng-template #header>
              <tr>
                <th>{{ 'goodsReceipts.list.purchaseOrder' | translate }}</th>
                <th>{{ 'common.supplier' | translate }}</th>
                <th>{{ 'invoiceMatching.readyReceipts' | translate }}</th>
                <th>{{ 'invoiceMatching.accepted' | translate }}</th>
                <th>{{ 'invoiceMatching.invoiced' | translate }}</th>
                <th>{{ 'invoiceMatching.invoices' | translate }}</th>
                <th></th>
              </tr>
            </ng-template>
            <ng-template #body let-row>
              <tr>
                <td>
                  <a [routerLink]="['/purchase-orders', row.purchaseOrderId]">{{ row.purchaseOrderNumber }}</a>
                  @if (row.hasVariance) {
                    <p-tag severity="danger" [value]="'invoiceMatching.variance' | translate" />
                  }
                </td>
                <td>{{ row.supplierName | localizedName: row.supplierArabicName }}</td>
                <td>{{ row.readyReceiptCount }}</td>
                <td>{{ row.acceptedQuantity | number: '1.0-4' }}</td>
                <td>{{ row.invoicedQuantity | number: '1.0-4' }}</td>
                <td>{{ row.invoiceCount }}</td>
                <td class="invoice-matching__row-actions">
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
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="7">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-file-check" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">{{ 'invoiceMatching.emptyTitle' | translate }}</p>
                    <p class="inventory-empty__subtitle">{{ 'invoiceMatching.emptySubtitle' | translate }}</p>
                  </div>
                </td>
              </tr>
            </ng-template>
          </p-table>
        </div>
      </div>

      <p-dialog
        [visible]="!!match()"
        (visibleChange)="onMatchDialogVisibleChange($event)"
        [modal]="true"
        [style]="{ width: '60rem' }"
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
            <p-table [value]="match.lines" styleClass="inventory-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.item' | translate }}</th>
                  <th>{{ 'invoiceMatching.ordered' | translate }}</th>
                  <th>{{ 'invoiceMatching.received' | translate }}</th>
                  <th>{{ 'invoiceMatching.accepted' | translate }}</th>
                  <th>{{ 'invoiceMatching.variance' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-line>
                <tr>
                  <td>{{ line.itemCode }} — {{ line.itemName | localizedName: line.itemArabicName }}</td>
                  <td>{{ line.orderedQuantity | number: '1.0-4' }}</td>
                  <td>{{ line.receivedQuantity | number: '1.0-4' }}</td>
                  <td>{{ line.acceptedQuantity | number: '1.0-4' }}</td>
                  <td>{{ line.quantityVariance | number: '1.0-4' }}</td>
                </tr>
              </ng-template>
            </p-table>

            <h3>{{ 'invoiceMatching.invoices' | translate }}</h3>
            @if (match.invoices.length === 0) {
              <p>{{ 'invoiceMatching.noInvoices' | translate }}</p>
            } @else {
              <p-table [value]="match.invoices" styleClass="inventory-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'invoiceMatching.invoiceNumber' | translate }}</th>
                    <th>{{ 'invoiceMatching.invoiceDate' | translate }}</th>
                    <th>{{ 'common.quantity' | translate }}</th>
                    <th>{{ 'invoiceMatching.amount' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-invoice>
                  <tr>
                    <td>{{ invoice.supplierInvoiceNumber }}</td>
                    <td>{{ invoice.invoiceDate }}</td>
                    <td>{{ invoice.invoicedQuantity | number: '1.0-4' }}</td>
                    <td>{{ invoice.invoicedAmount | number: '1.2-2' }}</td>
                    <td>
                      <p-tag
                        [severity]="matchSeverity(invoice.matchStatus)"
                        [value]="'invoiceMatching.status.' + invoice.matchStatus | translate"
                      />
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            }
          </div>
        }
      </p-dialog>

      <p-dialog
        [visible]="!!capturing()"
        (visibleChange)="onCaptureDialogVisibleChange($event)"
        [modal]="true"
        [style]="{ width: '34rem' }"
        [header]="'invoiceMatching.captureDialogTitle' | translate"
      >
        @if (capturing(); as row) {
          <form [formGroup]="captureForm" (ngSubmit)="submitCapture(row)" class="invoice-matching__form">
            <p class="invoice-matching__capture-target">{{ row.purchaseOrderNumber }}</p>

            <label class="invoice-matching__field" for="invoice-number">
              {{ 'invoiceMatching.invoiceNumber' | translate }}
              <input id="invoice-number" pInputText formControlName="supplierInvoiceNumber" />
            </label>

            <label class="invoice-matching__field" for="invoice-date">
              {{ 'invoiceMatching.invoiceDate' | translate }}
              <p-datepicker inputId="invoice-date" formControlName="invoiceDate" dateFormat="yy-mm-dd" />
            </label>

            <label class="invoice-matching__field" for="invoice-quantity">
              {{ 'common.quantity' | translate }}
              <input id="invoice-quantity" pInputText type="number" min="0" formControlName="invoicedQuantity" />
            </label>

            <label class="invoice-matching__field" for="invoice-amount">
              {{ 'invoiceMatching.amount' | translate }}
              <input id="invoice-amount" pInputText type="number" min="0" formControlName="invoicedAmount" />
            </label>

            <label class="invoice-matching__field" for="invoice-qty-tolerance">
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

            <label class="invoice-matching__field" for="invoice-price-tolerance">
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

            <div class="invoice-matching__dialog-actions">
              <p-button
                type="button"
                severity="secondary"
                [text]="true"
                [label]="'common.cancel' | translate"
                (onClick)="closeCaptureDialog()"
              />
              <p-button
                type="submit"
                [loading]="submitting()"
                [disabled]="captureForm.invalid"
                [label]="'invoiceMatching.captureInvoice' | translate"
              />
            </div>
          </form>
        }
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './invoice-matching.page.scss',
})
export class InvoiceMatchingPage {
  private readonly matchingService = inject(InvoiceMatchingService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly permissionService = inject(PermissionService);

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

  protected submitCapture(row: MatchingWorklistItem): void {
    if (this.captureForm.invalid) {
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
