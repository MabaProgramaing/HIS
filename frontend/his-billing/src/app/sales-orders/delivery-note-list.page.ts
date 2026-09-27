import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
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
  imports: [AppShellLayoutComponent, DecimalPipe, FormsModule, BillingNavComponent, InputComponent, SelectComponent, ButtonModule, CardModule, InputTextModule, TableModule, TagModule],
  providers: [SalesDocumentLookups],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="inv-page">
        <header class="inv-page__header">
          <div>
            <h1>Delivery Notes</h1>
            <p class="inv-page__subtitle">Deliveries are recorded from the Sales Orders page and issue their stock immediately. Invoice each delivery here: the draft invoice bills exactly what shipped, at the order's agreed pricing.</p>
          </div>
        </header>

        <p-card header="Delivery Notes">
          <div class="inv-page__row">
            <gl-select label="Fiscal Year" [options]="lookups.fiscalYears()" optionLabel="name" optionValue="id" placeholder="Select fiscal year..." [ngModel]="fiscalYearId()" (ngModelChange)="onFiscalYearChange($event)" />
            <gl-select label="Fiscal Period" [options]="lookups.fiscalPeriods()" optionLabel="name" optionValue="id" placeholder="Select period..." [ngModel]="fiscalPeriodId()" (ngModelChange)="fiscalPeriodId.set($event)" />
            <gl-input label="Date (invoice or return)" type="date" [ngModel]="invoiceDate()" (ngModelChange)="invoiceDate.set($event)" />
          </div>

          @if (notes().length === 0) {
            <div class="inv-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-truck" aria-hidden="true"></i></span>
              <p class="billing-empty__title">No deliveries yet</p>
              <p class="billing-empty__subtitle">Deliver a confirmed order from the Sales Orders page.</p>
            </div>
          } @else {
            <p-table [value]="notes()" dataKey="id" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th class="inv-page__toggle-col"><span class="inv-page__sr-only">Lines</span></th>
                  <th>Number</th>
                  <th>Sales Order</th>
                  <th>Customer</th>
                  <th>Date</th>
                  <th>Warehouse</th>
                  <th>Status</th>
                  <th>Invoice</th>
                  <th class="inv-page__actions-col">Actions</th>
                </tr>
              </ng-template>
              <ng-template #body let-note let-expanded="expanded">
                <tr>
                  <td class="inv-page__toggle-col">
                    <p-button type="button" [pRowToggler]="note" [text]="true" [rounded]="true" [icon]="expanded ? 'pi pi-chevron-down' : 'pi pi-chevron-right'" [ariaLabel]="(expanded ? 'Hide' : 'Show') + ' lines of ' + note.number" />
                  </td>
                  <td class="inv-page__number">{{ note.number }}</td>
                  <td>{{ note.salesOrderNumber }}</td>
                  <td>{{ note.customerCode }} -- {{ note.customerName }}</td>
                  <td>{{ note.deliveryDate }}</td>
                  <td>{{ note.warehouseName }}</td>
                  <td><p-tag [severity]="note.status === 'Invoiced' ? 'success' : note.status === 'Voided' ? 'danger' : 'info'" [value]="note.status" /></td>
                  <td>{{ note.salesInvoiceNumber ?? '--' }}</td>
                  <td class="inv-page__actions-col">
                    @if (note.status === 'Delivered') {
                      <p-button severity="success" [text]="true" label="Create Invoice" (onClick)="invoice(note)" />
                      <p-button severity="danger" [text]="true" label="Void" (onClick)="voidNote(note)" />
                    }
                  </td>
                </tr>
              </ng-template>
              <ng-template #expandedrow let-note>
                <tr>
                  <td colspan="9">
                    <table class="inv-page__lines">
                      <thead>
                        <tr><th>#</th><th>Item</th><th>Ordered</th><th>Shipped</th><th>Returned</th>@if (note.status === 'Invoiced') {<th>Return now</th>}</tr>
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
                                  [attr.aria-label]="'Quantity returned of ' + line.itemCode" />
                              </td>
                            }
                          </tr>
                        }
                      </tbody>
                    </table>
                    @if (note.status === 'Invoiced') {
                      <div class="inv-page__form-actions">
                        <input pInputText placeholder="Reason for the return" [ngModel]="returnReason()" (ngModelChange)="returnReason.set($event)" aria-label="Reason for the return" />
                        <p-button severity="secondary" label="Record Return" (onClick)="recordReturn(note)" />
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
      this.toastService.error('Choose the fiscal period to invoice into first.');
      return;
    }

    this.service.invoiceDelivery(note.id, { fiscalPeriodId, invoiceDate: this.invoiceDate(), acceptPricingChanges }, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(`Draft invoice created for ${note.number}. Post it from Sales Invoices.`);
        this.load();
      },
      error: async (err) => {
        if (!acceptPricingChanges && PRICING_CHANGED_CODES.includes(err?.error?.title)) {
          const accept = await this.confirmDialogService.confirm({
            title: 'Pricing has changed',
            message: `${err.error.detail} Invoice anyway at today's pricing?`,
            confirmLabel: 'Accept New Pricing',
            variant: 'danger',
          });

          if (accept) {
            void this.invoice(note, true);
          }

          return;
        }

        this.toastService.error(err?.error?.detail ?? 'Failed to create the invoice.');
      },
    });
  }

  protected setReturnQuantity(lineId: string, quantity: number | string | null): void {
    this.returnQuantities.update((q) => ({ ...q, [lineId]: Number(quantity) || 0 }));
  }

  /** Taken back before invoicing: goods return to stock and the order can deliver them again. */
  protected async voidNote(note: DeliveryNote): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: 'Void delivery',
      message: `Void ${note.number}? Its goods go back to stock and the order can deliver them again.`,
      confirmLabel: 'Void Delivery',
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.service.voidDelivery(note.id).subscribe({
      next: () => {
        this.toastService.success(`${note.number} voided; its goods are back in stock.`);
        this.load();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to void the delivery.'),
    });
  }

  /** Goods back after invoicing: on the shelf again, and the returned lines credited off the invoice. */
  protected recordReturn(note: DeliveryNote): void {
    const fiscalPeriodId = this.fiscalPeriodId();
    const quantities = this.returnQuantities();
    const lines = note.lines.filter((l) => (quantities[l.id] ?? 0) > 0).map((l) => ({ deliveryNoteLineId: l.id, quantity: quantities[l.id] }));

    if (!fiscalPeriodId) {
      this.toastService.error('Choose the fiscal period to credit the return into first.');
      return;
    }

    if (lines.length === 0) {
      this.toastService.error('Enter how much of each line came back.');
      return;
    }

    this.service
      .recordReturn(note.id, { returnDate: this.invoiceDate(), fiscalPeriodId, lines, reason: this.returnReason() || null }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success(`Return recorded for ${note.number}: goods back in stock and credited off ${note.salesInvoiceNumber}.`);
          this.returnQuantities.set({});
          this.returnReason.set('');
          this.load();
        },
        error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to record the return.'),
      });
  }

  private load(): void {
    this.service.listDeliveryNotes().subscribe((notes) => this.notes.set(notes));
  }
}
