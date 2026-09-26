import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, SelectComponent, ToastService } from '@greenland/his-shared';
import { CardModule } from 'primeng/card';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { SalesInvoice } from '../sales-invoices/sales-invoice.models';
import { SalesInvoiceService } from '../sales-invoices/sales-invoice.service';
import { SalesDocumentLookups, today } from '../sales-orders/sales-document-lookups';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { ReturnableInvoiceLine, SalesReturn, SalesReturnService } from './sales-return.service';

/**
 * Sales returns (spec §184, §186): pick a posted invoice, say how much of each line comes back, and the return
 * reverses that share of revenue, tax and the receivable. Goods that were delivered go back into the delivering
 * warehouse at the cost they shipped at, reversing their cost of sale.
 */
@Component({
  selector: 'his-billing-sales-return-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, DecimalPipe, FormsModule, BillingNavComponent, ButtonComponent, InputComponent, SelectComponent, CardModule, TableModule, TagModule],
  providers: [SalesDocumentLookups],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="inv-page">
        <header class="inv-page__header">
          <div>
            <h1>Sales Returns</h1>
            <p class="inv-page__subtitle">Take goods or services back against a posted invoice, in part or in full. A line can never return more than was sold on it.</p>
          </div>
        </header>

        <p-card header="New Return">
          <div class="inv-page__row">
            <gl-select label="Invoice" [options]="invoiceOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" placeholder="Select a posted invoice..." [ngModel]="invoiceId()" (ngModelChange)="onInvoiceChange($event)" />
            <gl-select label="Fiscal Year" [options]="lookups.fiscalYears()" optionLabel="name" optionValue="id" placeholder="Select fiscal year..." [ngModel]="fiscalYearId()" (ngModelChange)="onFiscalYearChange($event)" />
            <gl-select label="Fiscal Period" [options]="lookups.fiscalPeriods()" optionLabel="name" optionValue="id" placeholder="Select period..." [ngModel]="fiscalPeriodId()" (ngModelChange)="fiscalPeriodId.set($event)" />
            <gl-input label="Return Date" type="date" [ngModel]="returnDate()" (ngModelChange)="returnDate.set($event)" />
          </div>

          @if (returnable().length > 0) {
            <table class="inv-page__lines">
              <thead>
                <tr><th>#</th><th>Item / Description</th><th>Sold</th><th>Already Returned</th><th>Return Now</th></tr>
              </thead>
              <tbody>
                @for (line of returnable(); track line.salesInvoiceLineId) {
                  <tr>
                    <td>{{ line.lineNumber }}</td>
                    <td>{{ lineLabel(line) }}</td>
                    <td>{{ line.quantity | number: '1.0-4' }}</td>
                    <td>{{ line.returnedQuantity | number: '1.0-4' }}</td>
                    <td>
                      <gl-input
                        [label]="'Quantity for line ' + line.lineNumber"
                        type="number"
                        [ngModel]="quantities()[line.salesInvoiceLineId] ?? ''"
                        (ngModelChange)="setQuantity(line.salesInvoiceLineId, $event)"
                        [disabled]="line.returnableQuantity <= 0"
                        [errorMessage]="(quantities()[line.salesInvoiceLineId] ?? 0) > line.returnableQuantity ? 'At most ' + line.returnableQuantity : null"
                      />
                    </td>
                  </tr>
                }
              </tbody>
            </table>
            <gl-input label="Notes" [ngModel]="notes()" (ngModelChange)="notes.set($event)" />
            <div class="inv-page__form-actions">
              <gl-button [loading]="saving()" [disabled]="!canSubmit()" (pressed)="submit()">Post Return</gl-button>
            </div>
          }
        </p-card>

        <p-card header="Returns">
          @if (returns().length === 0) {
            <div class="inv-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-replay" aria-hidden="true"></i></span>
              <p class="billing-empty__title">No returns yet</p>
            </div>
          } @else {
            <p-table [value]="returns()" dataKey="id" styleClass="billing-table">
              <ng-template #header>
                <tr><th>Number</th><th>Invoice</th><th>Date</th><th>Net</th><th>Tax</th><th>Total</th><th>Restocked</th></tr>
              </ng-template>
              <ng-template #body let-r>
                <tr>
                  <td class="inv-page__number">{{ r.number }}</td>
                  <td>{{ r.salesInvoiceNumber }}</td>
                  <td>{{ r.returnDate }}</td>
                  <td>{{ r.netAmount | number: '1.2-2' }}</td>
                  <td>{{ r.taxAmount | number: '1.2-2' }}</td>
                  <td>{{ r.amount | number: '1.2-2' }}</td>
                  <td><p-tag [severity]="restocked(r) ? 'success' : 'secondary'" [value]="restocked(r) ? 'Yes' : 'No'" /></td>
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
export class SalesReturnListPage {
  private readonly service = inject(SalesReturnService);
  private readonly invoiceService = inject(SalesInvoiceService);
  private readonly toastService = inject(ToastService);
  protected readonly lookups = inject(SalesDocumentLookups);

  private readonly invoices = signal<SalesInvoice[]>([]);
  protected readonly returns = signal<SalesReturn[]>([]);
  protected readonly returnable = signal<ReturnableInvoiceLine[]>([]);
  protected readonly quantities = signal<Record<string, number | undefined>>({});
  protected readonly invoiceId = signal<string | null>(null);
  protected readonly fiscalYearId = signal<string | null>(null);
  protected readonly fiscalPeriodId = signal<string | null>(null);
  protected readonly returnDate = signal(today());
  protected readonly notes = signal('');
  protected readonly saving = signal(false);

  protected readonly invoiceOptions = computed(() =>
    this.invoices()
      .filter((i) => i.status === 'Posted' || i.status === 'PartiallyPaid')
      .map((i) => ({ id: i.id, label: `${i.number} -- ${i.customerCode} (balance ${i.balance.toFixed(2)})` })),
  );

  protected readonly canSubmit = computed(() => {
    const lines = this.returnable();
    const quantities = this.quantities();
    const chosen = lines.filter((l) => (quantities[l.salesInvoiceLineId] ?? 0) > 0);
    return (
      !!this.invoiceId() &&
      !!this.fiscalPeriodId() &&
      chosen.length > 0 &&
      chosen.every((l) => (quantities[l.salesInvoiceLineId] ?? 0) <= l.returnableQuantity)
    );
  });

  constructor() {
    this.invoiceService.list().subscribe((invoices) => this.invoices.set(invoices));
    this.load();
  }

  protected onFiscalYearChange(fiscalYearId: string | null): void {
    this.fiscalYearId.set(fiscalYearId);
    this.fiscalPeriodId.set(null);
    this.lookups.loadPeriods(fiscalYearId);
  }

  protected onInvoiceChange(invoiceId: string | null): void {
    this.invoiceId.set(invoiceId);
    this.quantities.set({});
    this.returnable.set([]);

    if (invoiceId) {
      this.service.returnable(invoiceId).subscribe((lines) => this.returnable.set(lines));
    }
  }

  protected setQuantity(lineId: string, value: string | number): void {
    const quantity = Number(value);
    this.quantities.update((q) => ({ ...q, [lineId]: Number.isFinite(quantity) ? quantity : 0 }));
  }

  protected lineLabel(line: ReturnableInvoiceLine): string {
    const item = line.itemId ? this.lookups.itemOptions().find((o) => o.id === line.itemId)?.label : null;
    return [item, line.description].filter(Boolean).join(': ');
  }

  protected restocked(r: SalesReturn): boolean {
    return r.lines.some((l) => l.restocked);
  }

  protected submit(): void {
    const invoiceId = this.invoiceId();
    const fiscalPeriodId = this.fiscalPeriodId();

    if (!invoiceId || !fiscalPeriodId) {
      return;
    }

    const quantities = this.quantities();
    const lines = this.returnable()
      .filter((l) => (quantities[l.salesInvoiceLineId] ?? 0) > 0)
      .map((l) => ({ salesInvoiceLineId: l.salesInvoiceLineId, quantity: quantities[l.salesInvoiceLineId] ?? 0 }));

    this.saving.set(true);
    this.service
      .create({ salesInvoiceId: invoiceId, fiscalPeriodId, returnDate: this.returnDate(), lines, notes: this.notes().trim() || null }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success('Return posted.');
          this.saving.set(false);
          this.notes.set('');
          this.onInvoiceChange(invoiceId);
          this.invoiceService.list().subscribe((invoices) => this.invoices.set(invoices));
          this.load();
        },
        error: (err) => {
          this.saving.set(false);
          this.toastService.error(err?.error?.detail ?? 'Failed to post the return.');
        },
      });
  }

  private load(): void {
    this.service.list().subscribe((returns) => this.returns.set(returns));
  }
}
