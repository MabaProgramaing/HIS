import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ConfirmDialogService, InputComponent, SelectComponent, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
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
  imports: [AppShellLayoutComponent, DecimalPipe, FormsModule, BillingNavComponent, InputComponent, SelectComponent, ButtonModule, CardModule, InputTextModule, TableModule, TagModule, TranslatePipe],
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

        <p-card [header]="'salesOrders.deliveryNotes.title' | translate">
          <div class="inv-page__row">
            <gl-select [label]="'salesOrders.doc.fiscalYear' | translate" [options]="lookups.fiscalYears()" optionLabel="name" optionValue="id" [placeholder]="'salesOrders.doc.selectFiscalYear' | translate" [ngModel]="fiscalYearId()" (ngModelChange)="onFiscalYearChange($event)" />
            <gl-select [label]="'salesOrders.doc.fiscalPeriod' | translate" [options]="lookups.fiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'salesOrders.doc.selectPeriod' | translate" [ngModel]="fiscalPeriodId()" (ngModelChange)="fiscalPeriodId.set($event)" />
            <gl-input [label]="'salesOrders.deliveryNotes.invoiceOrReturnDate' | translate" type="date" [ngModel]="invoiceDate()" (ngModelChange)="invoiceDate.set($event)" />
          </div>

          @if (notes().length === 0) {
            <div class="inv-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-truck" aria-hidden="true"></i></span>
              <p class="billing-empty__title">{{ 'salesOrders.deliveryNotes.emptyTitle' | translate }}</p>
              <p class="billing-empty__subtitle">{{ 'salesOrders.deliveryNotes.emptySubtitle' | translate }}</p>
            </div>
          } @else {
            <p-table [value]="notes()" dataKey="id" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th class="inv-page__toggle-col"><span class="inv-page__sr-only">{{ 'salesOrders.doc.lines' | translate }}</span></th>
                  <th>{{ 'salesOrders.doc.number' | translate }}</th>
                  <th>{{ 'salesOrders.deliveryNotes.salesOrder' | translate }}</th>
                  <th>{{ 'common.customer' | translate }}</th>
                  <th>{{ 'common.date' | translate }}</th>
                  <th>{{ 'salesOrders.deliveryNotes.warehouse' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
                  <th>{{ 'salesOrders.deliveryNotes.invoice' | translate }}</th>
                  <th class="inv-page__actions-col">{{ 'common.actions' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-note let-expanded="expanded">
                <tr>
                  <td class="inv-page__toggle-col">
                    <p-button type="button" [pRowToggler]="note" [text]="true" [rounded]="true" [icon]="expanded ? 'pi pi-chevron-down' : 'pi pi-chevron-right'" [ariaLabel]="expanded ? ('salesOrders.doc.hideLines' | translate: { number: note.number }) : ('salesOrders.doc.showLines' | translate: { number: note.number })" />
                  </td>
                  <td class="inv-page__number">{{ note.number }}</td>
                  <td>{{ note.salesOrderNumber }}</td>
                  <td>{{ note.customerCode }} -- {{ note.customerName }}</td>
                  <td>{{ note.deliveryDate }}</td>
                  <td>{{ note.warehouseName }}</td>
                  <td><p-tag [severity]="note.status === 'Invoiced' ? 'success' : note.status === 'Voided' ? 'danger' : 'info'" [value]="('salesOrders.deliveryStatus.' + note.status) | translate" /></td>
                  <td>{{ note.salesInvoiceNumber ?? '--' }}</td>
                  <td class="inv-page__actions-col">
                    @if (note.status === 'Delivered') {
                      <p-button severity="success" [text]="true" [label]="'salesOrders.deliveryNotes.createInvoice' | translate" (onClick)="invoice(note)" />
                      <p-button severity="danger" [text]="true" [label]="'common.void' | translate" (onClick)="voidNote(note)" />
                    }
                  </td>
                </tr>
              </ng-template>
              <ng-template #expandedrow let-note>
                <tr>
                  <td colspan="9">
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
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </p-card>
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
