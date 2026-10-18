import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormArray, FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ConfirmDialogService, InputComponent, SelectComponent, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { Observable, catchError, distinctUntilChanged, forkJoin, map, of, switchMap } from 'rxjs';
import { BillingNavComponent } from '../shared/billing-nav.component';
import {
  InvoiceLinesEditorComponent,
  createInvoiceDiscountForm,
  createInvoiceLineForm,
  toInvoiceDiscountRequest,
  toInvoiceLineRequest,
} from '../shared/invoice-lines-editor.component';
import { PRICING_CHANGED_CODES, SalesItemAvailability, SalesOrder, SalesOrderStatus } from './sales-order.models';
import { SalesDocumentLinesComponent } from './sales-document-lines.component';
import { PriceList } from '../price-lists/price-list.models';
import { PriceListService } from '../price-lists/price-list.service';
import { ISO_DATE_PATTERN, SalesDocumentLookups, today } from './sales-document-lookups';
import { SalesOrderService } from './sales-order.service';
import { CreditBreachService } from '../credit/credit-breach.service';
import { SalesControlBreachService } from '../sales-controls/sales-control-breach.service';
import { CompanyService } from '../shared/company.service';

const FULFILLING: SalesOrderStatus[] = ['Confirmed', 'Reserved', 'PartiallyDelivered'];

/**
 * Sales orders (spec §16, §126, §187): drafted with the invoice line editor, submitted for approval, confirmed
 * (which reserves the goods -- On Hand stays, Available drops), delivered in part or in full, and invoiced --
 * goods from their delivery notes, services directly from the order.
 */
@Component({
  selector: 'his-billing-sales-order-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DecimalPipe,
    DialogModule,
    FormsModule,
    ReactiveFormsModule,
    BillingNavComponent,
    InvoiceLinesEditorComponent,
    SalesDocumentLinesComponent,
    InputComponent,
    SelectComponent,
    ButtonModule,
    CardModule,
    InputTextModule,
    TableModule,
    TagModule,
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
            <h1>Sales Orders</h1>
            <p class="inv-page__subtitle">Confirming an order reserves its goods: they stay On Hand but leave Available, so nobody else can be promised them. Deliveries issue the stock; goods are invoiced from their delivery notes, services straight from the order.</p>
          </div>
          <p-button label="New Sales Order" icon="pi pi-plus" (onClick)="saveDialogOpen.set(true)" />
        </header>

        <p-dialog header="New Sales Order" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(64rem, 95vw)' }">
          <form [formGroup]="form" (ngSubmit)="save()" class="inv-page__form">
            <div class="inv-page__row">
              <gl-select label="Customer" [required]="true" formControlName="customerId" [options]="lookups.customerOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" placeholder="Select customer..." />
              @if (companyOptions().length > 0) {
                <gl-select label="Company" formControlName="companyId" [options]="companyOptions()" optionLabel="label" optionValue="id" [showClear]="true" placeholder="(the warehouse's company)" />
              }
              <gl-input label="Order Date" type="date" [required]="true" formControlName="orderDate" />
              <gl-input label="Requested Delivery" type="date" formControlName="requestedDeliveryDate" />
            </div>
            <div class="inv-page__row">
              <gl-select label="Ship From" formControlName="warehouseId" [options]="lookups.warehouseOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" placeholder="Needed for item lines" />
              <gl-select label="Contract" formControlName="contractId" [options]="lookups.contractOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" placeholder="None" />
              <gl-select label="Salesperson" formControlName="salespersonId" [options]="lookups.salespersonOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" placeholder="Unassigned" />
            </div>
            <div class="inv-page__row">
              <gl-input label="Description" formControlName="description" />
            </div>

            <div class="inv-page__row">
              <gl-select label="Price List" [options]="priceLists()" optionLabel="name" optionValue="id" [showClear]="true" placeholder="(type prices by hand)" [ngModel]="priceListId()" (ngModelChange)="priceListId.set($event)" [ngModelOptions]="{ standalone: true }" />
            </div>

            <his-billing-invoice-lines-editor
              [lines]="form.controls.lines"
              [invoiceDiscount]="form.controls.invoiceDiscount"
              [discountRuleSets]="lookups.discountRuleSets()"
              [items]="lookups.itemOptions()"
              [accounts]="lookups.accountOptions()"
              [taxCodes]="lookups.taxCodes()"
              [taxGroups]="lookups.taxGroups()"
              accountLabel="Revenue Account"
              [priceLookup]="priceLookup"
            />

            @if (availability().length > 0) {
              <table class="inv-page__lines">
                <thead>
                  <tr><th>Item</th><th>On Hand</th><th>Reserved</th><th>Available</th><th>Incoming</th></tr>
                </thead>
                <tbody>
                  @for (row of availability(); track row.itemId) {
                    <tr>
                      <td>{{ itemLabel(row.itemId) }}</td>
                      <td>{{ row.onHand | number: '1.0-4' }}</td>
                      <td>{{ row.reserved | number: '1.0-4' }}</td>
                      <td>{{ row.available | number: '1.0-4' }}</td>
                      <td>{{ row.incoming | number: '1.0-4' }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            }

            <div class="inv-page__form-actions">
              <p-button type="button" severity="secondary" label="Check Stock" [disabled]="!form.controls.warehouseId.value" (onClick)="checkAvailability()" />
              <p-button type="submit" [loading]="saving()" [disabled]="form.invalid" label="Create Draft Order" />
            </div>
          </form>
        </p-dialog>

        <p-card header="Sales Orders">
          <div class="inv-page__row">
            <gl-select label="Invoice Fiscal Year" [options]="lookups.fiscalYears()" optionLabel="name" optionValue="id" placeholder="For direct invoices..." [ngModel]="fiscalYearId()" (ngModelChange)="onFiscalYearChange($event)" [ngModelOptions]="{ standalone: true }" />
            <gl-select label="Invoice Fiscal Period" [options]="lookups.fiscalPeriods()" optionLabel="name" optionValue="id" placeholder="Select period..." [ngModel]="fiscalPeriodId()" (ngModelChange)="fiscalPeriodId.set($event)" [ngModelOptions]="{ standalone: true }" />
            <gl-input label="Invoice / Delivery Date" type="date" [ngModel]="documentDate()" (ngModelChange)="documentDate.set($event)" [ngModelOptions]="{ standalone: true }" />
          </div>

          @if (orders().length === 0) {
            <div class="inv-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-shopping-cart" aria-hidden="true"></i></span>
              <p class="billing-empty__title">No sales orders yet</p>
              <p class="billing-empty__subtitle">Create one above, or convert an accepted quotation.</p>
            </div>
          } @else {
            <p-table [value]="orders()" dataKey="id" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th class="inv-page__toggle-col"><span class="inv-page__sr-only">Lines</span></th>
                  <th>Number</th>
                  <th>Customer</th>
                  <th>Date</th>
                  <th>Ship From</th>
                  <th>Total</th>
                  <th>Status</th>
                  <th class="inv-page__actions-col">Actions</th>
                </tr>
              </ng-template>
              <ng-template #body let-order let-expanded="expanded">
                <tr>
                  <td class="inv-page__toggle-col">
                    <p-button type="button" [pRowToggler]="order" [text]="true" [rounded]="true" [icon]="expanded ? 'pi pi-chevron-down' : 'pi pi-chevron-right'" [ariaLabel]="(expanded ? 'Hide' : 'Show') + ' lines of ' + order.number" />
                  </td>
                  <td class="inv-page__number">{{ order.number }}</td>
                  <td>{{ order.customerCode }} -- {{ order.customerName }}</td>
                  <td>{{ order.orderDate }}</td>
                  <td>{{ order.warehouseName ?? '--' }}</td>
                  <td>{{ order.total | number: '1.2-2' }}</td>
                  <td><p-tag [severity]="statusSeverity(order.status)" [value]="order.status" /></td>
                  <td class="inv-page__actions-col">
                    @if (order.status === 'Draft') {
                      <p-button severity="secondary" [text]="true" label="Submit" (onClick)="change(order, 'submit')" />
                    }
                    @if (order.status === 'Submitted') {
                      <p-button severity="success" [text]="true" label="Confirm" (onClick)="change(order, 'confirm')" />
                    }
                    @if (order.status === 'Confirmed' || order.status === 'PartiallyDelivered') {
                      @if (hasUnreservedGoods(order)) {
                        <p-button severity="secondary" [text]="true" label="Reserve" (onClick)="change(order, 'reserve')" />
                      }
                    }
                    @if (isFulfilling(order) && hasGoodsToDeliver(order)) {
                      <p-button severity="secondary" [text]="true" label="Deliver All" (onClick)="deliver(order, null)" />
                    }
                    @if (hasServicesToInvoice(order)) {
                      <p-button severity="secondary" [text]="true" label="Direct Invoice" (onClick)="directInvoice(order)" />
                    }
                    @if (isCancellable(order)) {
                      <p-button severity="danger" [text]="true" label="Cancel" (onClick)="cancel(order)" />
                    }
                  </td>
                </tr>
              </ng-template>
              <ng-template #expandedrow let-order>
                <tr>
                  <td colspan="8">
                    <his-billing-sales-document-lines [lines]="order.lines" [lookups]="lookups" [showProgress]="true" />
                    @if (isFulfilling(order) && hasGoodsToDeliver(order)) {
                      <div class="inv-page__form">
                        <p class="inv-page__subtitle">Partial delivery -- ship these quantities now:</p>
                        @for (line of order.lines; track line.id) {
                          @if (line.itemId && line.quantity > line.deliveredQuantity) {
                            <label class="inv-page__field">
                              Line {{ line.lineNumber }} -- {{ line.itemCode }} (open {{ line.quantity - line.deliveredQuantity | number: '1.0-4' }})
                              <input pInputText type="number" min="0" [max]="line.quantity - line.deliveredQuantity" step="any" [ngModel]="partialQuantity(line.id)" (ngModelChange)="setPartialQuantity(line.id, $event)" [ngModelOptions]="{ standalone: true }" />
                            </label>
                          }
                        }
                        <div class="inv-page__form-actions">
                          <p-button severity="secondary" label="Record Partial Delivery" (onClick)="deliver(order, partialLines(order))" />
                        </div>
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
export class SalesOrderListPage {
  private readonly service = inject(SalesOrderService);
  private readonly toastService = inject(ToastService);
  private readonly creditBreach = inject(CreditBreachService);
  private readonly salesControlBreach = inject(SalesControlBreachService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly saveDialogOpen = signal(false);
  protected readonly lookups = inject(SalesDocumentLookups);
  protected readonly companyOptions = signal<{ id: string; label: string }[]>([]);
  private readonly priceListService = inject(PriceListService);
  protected readonly priceLists = signal<PriceList[]>([]);
  protected readonly priceListId = signal<string | null>(null);

  /** Fills a line's unit price from the chosen price list, at the document's date and the line's quantity. */
  protected readonly priceLookup = (itemId: string, quantity: number): Observable<number | null> => {
    const priceListId = this.priceListId();
    const asOf = this.form.getRawValue().orderDate;
    return priceListId && asOf
      ? this.priceListService.resolvePrice(priceListId, itemId, quantity, asOf).pipe(map((r) => r.price), catchError(() => of(null)))
      : of(null);
  };

  protected readonly orders = signal<SalesOrder[]>([]);
  protected readonly saving = signal(false);
  protected readonly availability = signal<SalesItemAvailability[]>([]);
  protected readonly fiscalYearId = signal<string | null>(null);
  protected readonly fiscalPeriodId = signal<string | null>(null);
  protected readonly documentDate = signal(today());
  private readonly partialQuantities = signal<Record<string, number>>({});

  protected readonly form = this.formBuilder.nonNullable.group({
    customerId: [null as string | null, Validators.required],
    companyId: [null as string | null],
    orderDate: [today(), [Validators.required, Validators.pattern(ISO_DATE_PATTERN)]],
    requestedDeliveryDate: [''],
    warehouseId: [null as string | null],
    contractId: [null as string | null],
    salespersonId: [null as string | null],
    description: [''],
    lines: new FormArray([createInvoiceLineForm()], Validators.minLength(1)),
    invoiceDiscount: createInvoiceDiscountForm(),
  });

  constructor() {
    inject(CompanyService).list().subscribe((companies) => this.companyOptions.set(companies.map((c) => ({ id: c.id, label: `${c.code} -- ${c.name}` }))));
    this.priceListService.list(false).subscribe((lists) => this.priceLists.set(lists));
    this.load();

    this.form.valueChanges
      .pipe(
        map(() => this.form.getRawValue()),
        map(({ customerId, contractId, orderDate }) => ({ customerId, contractId, date: orderDate })),
        distinctUntilChanged((a, b) => a.customerId === b.customerId && a.contractId === b.contractId && a.date === b.date),
        switchMap((party) => (party.customerId && ISO_DATE_PATTERN.test(party.date) ? this.lookups.ruleSetsFor(party.customerId, party.contractId, party.date) : of([]))),
        takeUntilDestroyed(),
      )
      .subscribe((sets) => this.lookups.discountRuleSets.set(sets));
  }

  protected statusSeverity(status: SalesOrderStatus): 'secondary' | 'success' | 'info' | 'warn' | 'danger' {
    if (status === 'Invoiced' || status === 'Delivered') return 'success';
    if (status === 'Confirmed' || status === 'Reserved') return 'info';
    if (status === 'PartiallyDelivered' || status === 'PendingApproval') return 'warn';
    if (status === 'Cancelled') return 'danger';
    return 'secondary';
  }

  protected isFulfilling(order: SalesOrder): boolean {
    return FULFILLING.includes(order.status);
  }

  protected hasUnreservedGoods(order: SalesOrder): boolean {
    return order.lines.some((l) => l.itemId && l.quantity - l.deliveredQuantity - l.reservedQuantity > 0);
  }

  protected hasGoodsToDeliver(order: SalesOrder): boolean {
    return order.lines.some((l) => l.itemId && l.quantity > l.deliveredQuantity);
  }

  protected hasServicesToInvoice(order: SalesOrder): boolean {
    return (this.isFulfilling(order) || order.status === 'Delivered') && order.lines.some((l) => !l.itemId && l.quantity > l.invoicedQuantity);
  }

  protected isCancellable(order: SalesOrder): boolean {
    return !['PendingApproval', 'PartiallyDelivered', 'Delivered', 'Invoiced', 'Cancelled'].includes(order.status) && order.lines.every((l) => l.invoicedQuantity === 0);
  }

  protected itemLabel(itemId: string): string {
    return this.lookups.itemOptions().find((i) => i.id === itemId)?.label ?? itemId;
  }

  protected partialQuantity(lineId: string): number {
    return this.partialQuantities()[lineId] ?? 0;
  }

  protected setPartialQuantity(lineId: string, quantity: number | null): void {
    this.partialQuantities.update((all) => ({ ...all, [lineId]: Number(quantity) || 0 }));
  }

  protected partialLines(order: SalesOrder): { salesOrderLineId: string; quantity: number }[] {
    return order.lines
      .map((l) => ({ salesOrderLineId: l.id, quantity: this.partialQuantity(l.id) }))
      .filter((l) => l.quantity > 0);
  }

  protected onFiscalYearChange(fiscalYearId: string | null): void {
    this.fiscalYearId.set(fiscalYearId);
    this.fiscalPeriodId.set(null);
    this.lookups.loadPeriods(fiscalYearId);
  }

  protected checkAvailability(): void {
    const { warehouseId, lines } = this.form.getRawValue();
    const itemIds = [...new Set(lines.map((l) => l.itemId).filter((id): id is string => !!id))];

    if (!warehouseId || itemIds.length === 0) {
      this.availability.set([]);
      return;
    }

    forkJoin(itemIds.map((itemId) => this.service.availability(itemId, warehouseId))).subscribe({
      next: (rows) => this.availability.set(rows),
      error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to load stock availability.'),
    });
  }

  protected save(): void {
    const value = this.form.getRawValue();

    if (this.form.invalid || value.customerId === null) {
      return;
    }

    this.saving.set(true);

    this.service
      .createOrder(
        {
          customerId: value.customerId,
          companyId: value.companyId,
          orderDate: value.orderDate,
          requestedDeliveryDate: value.requestedDeliveryDate || null,
          warehouseId: value.warehouseId,
          description: value.description || null,
          contractId: value.contractId,
          salespersonId: value.salespersonId,
          ...toInvoiceDiscountRequest(value.invoiceDiscount),
          lines: value.lines.map((line) => {
            const { accountId, ...request } = toInvoiceLineRequest(line);
            return { ...request, revenueAccountId: accountId };
          }),
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.saveDialogOpen.set(false);
          this.toastService.success('Sales order created.');
          this.form.controls.lines.clear();
          this.form.controls.lines.push(createInvoiceLineForm());
          this.form.reset({ orderDate: today(), requestedDeliveryDate: '', description: '' });
          this.availability.set([]);
          this.saving.set(false);
          this.load();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? 'Failed to create sales order.');
          this.saving.set(false);
        },
      });
  }

  protected change(order: SalesOrder, action: 'submit' | 'confirm' | 'reserve'): void {
    this.service.changeOrder(order.id, action).subscribe({
      next: () => {
        this.toastService.success(`Sales order ${order.number} updated.`);
        this.load();
      },
      error: async (err) => {
        const handled =
          (await this.creditBreach.resolve(err, 'SalesOrder', order.id, () => this.service.changeOrder(order.id, action, true), () => this.load())) ||
          (await this.salesControlBreach.resolve(err, 'SalesOrder', order.id, () => this.service.changeOrder(order.id, action, false, true), () => this.load()));

        if (!handled) {
          this.toastService.error(err?.error?.detail ?? 'Failed to update sales order.');
        }
      },
    });
  }

  protected async cancel(order: SalesOrder): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: 'Cancel sales order',
      message: `Cancel ${order.number}? Any stock reserved for it goes back to Available.`,
      confirmLabel: 'Cancel Order',
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.service.changeOrder(order.id, 'cancel').subscribe({
      next: () => {
        this.toastService.success('Sales order cancelled.');
        this.load();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to cancel sales order.'),
    });
  }

  protected deliver(order: SalesOrder, lines: { salesOrderLineId: string; quantity: number }[] | null): void {
    if (lines !== null && lines.length === 0) {
      this.toastService.error('Enter a quantity for at least one line.');
      return;
    }

    const request = (overrideCreditLimit: boolean) =>
      this.service.createDeliveryNote(
        { salesOrderId: order.id, deliveryDate: this.documentDate(), notes: null, lines, overrideCreditLimit },
        crypto.randomUUID(),
      );
    const delivered = () => {
      this.toastService.success('Delivery recorded and stock issued. Invoice it from Delivery Notes.');
      this.partialQuantities.set({});
      this.load();
    };

    request(false).subscribe({
      next: delivered,
      // The customer's credit is checked again before goods leave; an over-limit delivery can be overridden or sent for approval.
      error: async (err) => {
        const handled = await this.creditBreach.resolve(err, 'SalesOrder', order.id, () => request(true).pipe(map(() => undefined)), delivered);

        if (!handled) {
          this.toastService.error(err?.error?.detail ?? 'Failed to record the delivery.');
        }
      },
    });
  }

  protected async directInvoice(order: SalesOrder, acceptPricingChanges = false): Promise<void> {
    const fiscalPeriodId = this.fiscalPeriodId();

    if (!fiscalPeriodId) {
      this.toastService.error('Choose the fiscal period to invoice into first.');
      return;
    }

    this.service.directInvoice(order.id, { fiscalPeriodId, invoiceDate: this.documentDate(), acceptPricingChanges }, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Draft invoice created for the services. Post it from Sales Invoices.');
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
            void this.directInvoice(order, true);
          }

          return;
        }

        this.toastService.error(err?.error?.detail ?? 'Failed to create the invoice.');
      },
    });
  }

  private load(): void {
    this.service.listOrders().subscribe((orders) => this.orders.set(orders));
  }
}
