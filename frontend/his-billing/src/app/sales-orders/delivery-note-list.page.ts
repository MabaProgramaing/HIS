import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent,
  ConfirmDialogService,
  DataTableCellDirective,
  DataTableComponent,
  DataTableExpansionDirective,
  InputComponent,
  SelectComponent,
  ToastService,
  type DataTableColumn,
  type DataTableRowAction,
} from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { InputTextModule } from 'primeng/inputtext';
import { TagModule } from 'primeng/tag';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { DeliveryNote, PRICING_CHANGED_CODES } from './sales-order.models';
import { SalesDocumentLookups, today } from './sales-document-lookups';
import { SalesOrderService } from './sales-order.service';

/**
 * Delivery notes (spec §16 "Delivery Notes", "Invoice from Delivery"): what actually shipped against each
 * sales order, beside what was ordered. A delivered note is billed with one click -- the draft invoice
 * carries the order's price, discount and tax for exactly the quantity shipped.
 */
@Component({
  selector: 'his-billing-delivery-note-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DataTableCellDirective,
    DataTableComponent,
    DataTableExpansionDirective,
    DecimalPipe,
    FormsModule,
    BillingNavComponent,
    InputComponent,
    SelectComponent,
    ButtonModule,
    CardModule,
    InputTextModule,
    TagModule,
    TranslatePipe,
  ],
  providers: [SalesDocumentLookups],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="inv-page">
        <header class="inv-page__header">
          <div>
            <h1>{{ 'salesOrders.deliveryNotes.title' | translate }}</h1>
            <p class="inv-page__subtitle">{{ 'salesOrders.deliveryNotes.subtitle' | translate }}</p>
          </div>
        </header>

        <div class="inv-page__row">
          <gl-select [label]="'salesOrders.doc.fiscalYear' | translate" [options]="lookups.fiscalYears()" optionLabel="name" optionValue="id" [placeholder]="'salesOrders.doc.selectFiscalYear' | translate" [ngModel]="fiscalYearId()" (ngModelChange)="onFiscalYearChange($event)" />
          <gl-select [label]="'salesOrders.doc.fiscalPeriod' | translate" [options]="lookups.fiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'salesOrders.doc.selectPeriod' | translate" [ngModel]="fiscalPeriodId()" (ngModelChange)="fiscalPeriodId.set($event)" />
          <gl-input [label]="'salesOrders.deliveryNotes.invoiceOrReturnDate' | translate" type="date" [ngModel]="invoiceDate()" (ngModelChange)="invoiceDate.set($event)" />
        </div>

        <gl-data-table
          [items]="notes()"
          [columns]="columns()"
          [lazy]="false"
          [rowKey]="'id'"
          [expandable]="true"
          [title]="'salesOrders.deliveryNotes.title' | translate"
          [rowActions]="rowActions()"
        >
          <ng-template glCell="status" let-note>
            <p-tag [severity]="note.status === 'Invoiced' ? 'success' : note.status === 'Voided' ? 'danger' : 'info'" [value]="('salesOrders.deliveryStatus.' + note.status) | translate" />
          </ng-template>
          <ng-template glExpansion let-note>
            <table class="inv-page__lines">
              <thead>
                <tr><th>#</th><th>{{ 'salesOrders.doc.item' | translate }}</th><th>{{ 'salesOrders.deliveryNotes.ordered' | translate }}</th><th>{{ 'salesOrders.deliveryNotes.shipped' | translate }}</th><th>{{ 'salesOrders.deliveryNotes.returned' | translate }}</th>@if (note.status === 'Invoiced') {<th>{{ 'salesOrders.deliveryNotes.returnNow' | translate }}</th>}</tr>
              </thead>
              <tbody>
                @for (line of note.lines; track line.id) {
                  <tr>
                    <td>{{ line.lineNumber }}</td>
                    <td>{{ line.itemCode }} -- {{ line.itemName }}</td>
                    <td>{{ line.orderedQuantity | number: '1.0-4' }}</td>
                    <td>{{ line.quantity | number: '1.0-4' }}</td>
                    <td>{{ line.returnedQuantity | number: '1.0-4' }}</td>
                    @if (note.status === 'Invoiced') {
                      <td>
                        <input pInputText type="number" min="0" [max]="line.quantity - line.returnedQuantity" step="any"
                          [disabled]="line.quantity - line.returnedQuantity <= 0"
                          [ngModel]="returnQuantities()[line.id] ?? null" (ngModelChange)="setReturnQuantity(line.id, $event)"
                          [attr.aria-label]="'salesOrders.deliveryNotes.quantityReturnedOf' | translate: { item: line.itemCode }" />
                      </td>
                    }
                  </tr>
                }
              </tbody>
            </table>
            @if (note.status === 'Invoiced') {
              <div class="inv-page__form-actions">
                <input pInputText [placeholder]="'salesOrders.deliveryNotes.returnReason' | translate" [ngModel]="returnReason()" (ngModelChange)="returnReason.set($event)" [attr.aria-label]="'salesOrders.deliveryNotes.returnReason' | translate" />
                <p-button severity="secondary" [label]="'salesOrders.deliveryNotes.recordReturn' | translate" (onClick)="recordReturn(note)" />
              </div>
            }
          </ng-template>
        </gl-data-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../sales-invoices/sales-invoice-list.page.scss',
})
export class DeliveryNoteListPage {
  private readonly service = inject(SalesOrderService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  protected readonly lookups = inject(SalesDocumentLookups);

  protected readonly notes = signal<DeliveryNote[]>([]);
  protected readonly fiscalYearId = signal<string | null>(null);
  protected readonly fiscalPeriodId = signal<string | null>(null);
  protected readonly invoiceDate = signal(today());
  protected readonly returnQuantities = signal<Record<string, number>>({});
  protected readonly returnReason = signal('');

  constructor() {
    this.load();
  }

  protected readonly columns = computed<DataTableColumn<DeliveryNote>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'number', header: this.translate.instant('salesOrders.doc.number'), alwaysVisible: true, cell: (row) => row.number },
      { key: 'salesOrder', header: this.translate.instant('salesOrders.deliveryNotes.salesOrder'), cell: (row) => row.salesOrderNumber },
      { key: 'customer', header: this.translate.instant('common.customer'), cell: (row) => `${row.customerCode} -- ${row.customerName}` },
      { key: 'date', header: this.translate.instant('common.date'), cell: (row) => row.deliveryDate },
      { key: 'warehouse', header: this.translate.instant('salesOrders.deliveryNotes.warehouse'), cell: (row) => row.warehouseName },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
      { key: 'invoice', header: this.translate.instant('salesOrders.deliveryNotes.invoice'), cell: (row) => row.salesInvoiceNumber ?? '--' },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<DeliveryNote>[]>(() => {
    this.translate.currentLang();
    return [
      { icon: 'pi pi-file', label: this.translate.instant('salesOrders.deliveryNotes.createInvoice'), severity: 'success', visible: (row) => row.status === 'Delivered', onClick: (row) => this.invoice(row) },
      { icon: 'pi pi-ban', label: this.translate.instant('common.void'), severity: 'danger', visible: (row) => row.status === 'Delivered', onClick: (row) => this.voidNote(row) },
    ];
  });

  protected onFiscalYearChange(fiscalYearId: string | null): void {
    this.fiscalYearId.set(fiscalYearId);
    this.fiscalPeriodId.set(null);
    this.lookups.loadPeriods(fiscalYearId);
  }

  protected async invoice(note: DeliveryNote, acceptPricingChanges = false): Promise<void> {
    const fiscalPeriodId = this.fiscalPeriodId();

    if (!fiscalPeriodId) {
      this.toastService.error(this.translate.instant('salesOrders.doc.choosePeriodFirst'));
      return;
    }

    this.service.invoiceDelivery(note.id, { fiscalPeriodId, invoiceDate: this.invoiceDate(), acceptPricingChanges }, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('salesOrders.deliveryNotes.invoiced', { number: note.number }));
        this.load();
      },
      error: async (err) => {
        if (!acceptPricingChanges && PRICING_CHANGED_CODES.includes(err?.error?.title)) {
          const accept = await this.confirmDialogService.confirm({
            title: this.translate.instant('salesOrders.doc.pricingChangedTitle'),
            message: `${err.error.detail} ${this.translate.instant('salesOrders.doc.invoiceAnyway')}`,
            confirmLabel: this.translate.instant('salesOrders.doc.acceptNewPricing'),
            variant: 'danger',
          });

          if (accept) {
            void this.invoice(note, true);
          }

          return;
        }

        this.toastService.error(err?.error?.detail ?? this.translate.instant('salesOrders.deliveryNotes.invoiceFailed'));
      },
    });
  }

  protected setReturnQuantity(lineId: string, quantity: number | string | null): void {
    this.returnQuantities.update((q) => ({ ...q, [lineId]: Number(quantity) || 0 }));
  }

  protected recordReturn(note: DeliveryNote): void {
    const fiscalPeriodId = this.fiscalPeriodId();
    const quantities = this.returnQuantities();
    const lines = note.lines.filter((l) => (quantities[l.id] ?? 0) > 0).map((l) => ({ deliveryNoteLineId: l.id, quantity: quantities[l.id] }));

    if (!fiscalPeriodId) {
      this.toastService.error(this.translate.instant('salesOrders.deliveryNotes.chooseReturnPeriod'));
      return;
    }

    if (lines.length === 0) {
      this.toastService.error(this.translate.instant('salesOrders.deliveryNotes.enterReturnQuantities'));
      return;
    }

    this.service
      .recordReturn(note.id, { returnDate: this.invoiceDate(), fiscalPeriodId, lines, reason: this.returnReason() || null }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('salesOrders.deliveryNotes.returnRecorded', { number: note.number, invoice: note.salesInvoiceNumber }));
          this.returnQuantities.set({});
          this.returnReason.set('');
          this.load();
        },
        error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('salesOrders.deliveryNotes.returnFailed')),
      });
  }

  protected async voidNote(note: DeliveryNote): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('salesOrders.deliveryNotes.voidTitle', { number: note.number }),
      message: this.translate.instant('salesOrders.deliveryNotes.voidMessage'),
      confirmLabel: this.translate.instant('salesOrders.deliveryNotes.voidConfirm'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.service.voidDeliveryNote(note.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('salesOrders.deliveryNotes.voided', { number: note.number }));
        this.load();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('salesOrders.deliveryNotes.voidFailed')),
    });
  }

  private load(): void {
    this.service.listDeliveryNotes().subscribe((notes) => this.notes.set(notes));
  }
}
