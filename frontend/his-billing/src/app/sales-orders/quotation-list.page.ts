import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormArray, FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ConfirmDialogService, InputComponent, SelectComponent, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { distinctUntilChanged, map, of, switchMap } from 'rxjs';
import { BillingNavComponent } from '../shared/billing-nav.component';
import {
  InvoiceLinesEditorComponent,
  createInvoiceDiscountForm,
  createInvoiceLineForm,
  toInvoiceDiscountRequest,
  toInvoiceLineRequest,
} from '../shared/invoice-lines-editor.component';
import { Quotation, QuotationAction, QuotationStatus, PRICING_CHANGED_CODES } from './sales-order.models';
import { SalesDocumentLinesComponent } from './sales-document-lines.component';
import { SalesOrderService } from './sales-order.service';
import { SalesDocumentLookups, addDays, today, ISO_DATE_PATTERN } from './sales-document-lookups';
import { PriceListService } from '../price-lists/price-list.service';
import { PriceLookup } from '../shared/invoice-lines-editor.component';

/**
 * Quotations (spec §16 "Quotations", "Quote Versions"): drafted with the same line editor and Discount Engine
 * as invoices, sent, accepted or rejected, revised as numbered versions, and turned into a Sales Order in one
 * step once accepted.
 */
@Component({
  selector: 'his-billing-quotation-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DecimalPipe,
    FormsModule,
    ReactiveFormsModule,
    BillingNavComponent,
    InvoiceLinesEditorComponent,
    SalesDocumentLinesComponent,
    InputComponent,
    SelectComponent,
    ButtonModule,
    CardModule,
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
            <h1>Quotations</h1>
            <p class="inv-page__subtitle">Priced exactly as the invoice will be. A sent quotation is never edited -- revise it to issue the next version. Once the customer accepts, convert it to a sales order without re-keying anything.</p>
          </div>
        </header>

        <p-card header="New Quotation">
          <form [formGroup]="form" (ngSubmit)="save()" class="inv-page__form">
            <div class="inv-page__row">
              <gl-select label="Customer" [required]="true" formControlName="customerId" [options]="lookups.customerOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" placeholder="Select customer..." />
              <gl-input label="Quotation Date" type="date" [required]="true" formControlName="quotationDate" />
              <gl-input label="Valid Until" type="date" [required]="true" formControlName="validUntil" />
            </div>
            <div class="inv-page__row">
              <gl-select label="Contract" formControlName="contractId" [options]="lookups.contractOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" placeholder="None" />
              <gl-select label="Salesperson" formControlName="salespersonId" [options]="lookups.salespersonOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" placeholder="Unassigned" />
              <gl-input label="Description" formControlName="description" />
            </div>

            <his-billing-invoice-lines-editor
              [lines]="form.controls.lines"
              [invoiceDiscount]="form.controls.invoiceDiscount"
              [discountRuleSets]="discountRuleSets()"
              [items]="lookups.itemOptions()"
              [accounts]="lookups.accountOptions()"
              [taxCodes]="lookups.taxCodes()"
              [taxGroups]="lookups.taxGroups()"
              [priceLookup]="priceLookup()"
              accountLabel="Revenue Account"
            />

            <div class="inv-page__form-actions">
              <p-button type="submit" [loading]="saving()" [disabled]="form.invalid" label="Create Draft Quotation" />
            </div>
          </form>
        </p-card>

        <p-card header="Quotations">
          @if (quotations().length === 0) {
            <div class="inv-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-file-edit" aria-hidden="true"></i></span>
              <p class="billing-empty__title">No quotations yet</p>
              <p class="billing-empty__subtitle">Create one using the form above.</p>
            </div>
          } @else {
            <div class="inv-page__row">
              <gl-select label="Orders ship from" [options]="lookups.warehouseOptions()" optionLabel="label" optionValue="id" placeholder="Warehouse for converted orders..." [ngModel]="shipFromWarehouseId()" (ngModelChange)="shipFromWarehouseId.set($event)" [ngModelOptions]="{ standalone: true }" />
            </div>
            <p-table [value]="quotations()" dataKey="id" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th class="inv-page__toggle-col"><span class="inv-page__sr-only">Lines</span></th>
                  <th>Number</th>
                  <th>Customer</th>
                  <th>Date</th>
                  <th>Valid Until</th>
                  <th>Total</th>
                  <th>Status</th>
                  <th class="inv-page__actions-col">Actions</th>
                </tr>
              </ng-template>
              <ng-template #body let-quotation let-expanded="expanded">
                <tr>
                  <td class="inv-page__toggle-col">
                    <p-button type="button" [pRowToggler]="quotation" [text]="true" [rounded]="true" [icon]="expanded ? 'pi pi-chevron-down' : 'pi pi-chevron-right'" [ariaLabel]="(expanded ? 'Hide' : 'Show') + ' lines of ' + quotation.number" />
                  </td>
                  <td class="inv-page__number">{{ quotation.number }} <small>rev {{ quotation.revision }}</small></td>
                  <td>{{ quotation.customerCode }} -- {{ quotation.customerName }}</td>
                  <td>{{ quotation.quotationDate }}</td>
                  <td>{{ quotation.validUntil }}</td>
                  <td>{{ quotation.total | number: '1.2-2' }}</td>
                  <td><p-tag [severity]="statusSeverity(quotation.status)" [value]="quotation.status" /></td>
                  <td class="inv-page__actions-col">
                    @switch (quotation.status) {
                      @case ('Draft') {
                        <p-button severity="secondary" [text]="true" label="Send" (onClick)="change(quotation, 'send')" />
                        <p-button severity="secondary" [text]="true" label="Revise" (onClick)="revise(quotation)" />
                        <p-button severity="danger" [text]="true" label="Cancel" (onClick)="change(quotation, 'cancel')" />
                      }
                      @case ('Sent') {
                        <p-button severity="success" [text]="true" label="Accept" (onClick)="change(quotation, 'accept')" />
                        <p-button severity="danger" [text]="true" label="Reject" (onClick)="change(quotation, 'reject')" />
                        @if (quotation.validUntil < todayIso) {
                          <p-button severity="secondary" [text]="true" label="Expire" (onClick)="change(quotation, 'expire')" />
                        }
                        <p-button severity="secondary" [text]="true" label="Revise" (onClick)="revise(quotation)" />
                      }
                      @case ('PendingApproval') {
                        <p-button severity="danger" [text]="true" label="Cancel" (onClick)="change(quotation, 'cancel')" />
                      }
                      @case ('Accepted') {
                        <p-button severity="success" [text]="true" label="Convert to Order" (onClick)="convert(quotation)" />
                      }
                      @case ('Rejected') {
                        <p-button severity="secondary" [text]="true" label="Revise" (onClick)="revise(quotation)" />
                      }
                      @case ('Expired') {
                        <p-button severity="secondary" [text]="true" label="Revise" (onClick)="revise(quotation)" />
                      }
                    }
                  </td>
                </tr>
              </ng-template>
              <ng-template #expandedrow let-quotation>
                <tr>
                  <td colspan="8">
                    <his-billing-sales-document-lines [lines]="quotation.lines" [lookups]="lookups" />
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
export class QuotationListPage {
  private readonly service = inject(SalesOrderService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly lookups = inject(SalesDocumentLookups);

  protected readonly quotations = signal<Quotation[]>([]);
  protected readonly discountRuleSets = this.lookups.discountRuleSets;
  protected readonly saving = signal(false);
  protected readonly todayIso = today();
  /** Where an order converted from a quotation ships its goods from. */
  protected readonly shipFromWarehouseId = signal<string | null>(null);

  private readonly priceListService = inject(PriceListService);
  protected readonly priceLookup = signal<PriceLookup | null>(null);

  protected readonly form = this.formBuilder.nonNullable.group({
    customerId: [null as string | null, Validators.required],
    quotationDate: [today(), [Validators.required, Validators.pattern(ISO_DATE_PATTERN)]],
    validUntil: [addDays(today(), 30), [Validators.required, Validators.pattern(ISO_DATE_PATTERN)]],
    contractId: [null as string | null],
    salespersonId: [null as string | null],
    description: [''],
    lines: new FormArray([createInvoiceLineForm()], Validators.minLength(1)),
    invoiceDiscount: createInvoiceDiscountForm(),
  });

  constructor() {
    this.load();

    this.form.valueChanges
      .pipe(
        map(() => this.form.getRawValue()),
        map(({ customerId, contractId, quotationDate }) => ({ customerId, contractId, date: quotationDate })),
        distinctUntilChanged((a, b) => a.customerId === b.customerId && a.contractId === b.contractId && a.date === b.date),
        switchMap((party) => (party.customerId && ISO_DATE_PATTERN.test(party.date) ? this.lookups.ruleSetsFor(party.customerId, party.contractId, party.date) : of([]))),
        takeUntilDestroyed(),
      )
      .subscribe((sets) => this.discountRuleSets.set(sets));

    // Picking an item fills its price from the customer's price list for this date (spec §17-18).
    this.form.valueChanges
      .pipe(
        map(() => this.form.getRawValue()),
        map(({ customerId, quotationDate }) => ({ customerId, date: quotationDate })),
        distinctUntilChanged((a, b) => a.customerId === b.customerId && a.date === b.date),
        takeUntilDestroyed(),
      )
      .subscribe(({ customerId, date }) =>
        this.priceLookup.set(customerId && ISO_DATE_PATTERN.test(date) ? this.priceListService.salesPriceLookup(customerId, date) : null),
      );
  }

  protected statusSeverity(status: QuotationStatus): 'secondary' | 'success' | 'info' | 'warn' | 'danger' {
    if (status === 'Accepted' || status === 'Converted') return 'success';
    if (status === 'Sent') return 'info';
    if (status === 'PendingApproval') return 'warn';
    if (status === 'Draft' || status === 'Superseded') return 'secondary';
    if (status === 'Expired') return 'warn';
    return 'danger';
  }

  protected save(): void {
    const value = this.form.getRawValue();

    if (this.form.invalid || value.customerId === null) {
      return;
    }

    this.saving.set(true);

    this.service
      .createQuotation(
        {
          customerId: value.customerId,
          quotationDate: value.quotationDate,
          validUntil: value.validUntil,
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
          this.toastService.success('Quotation created.');
          this.form.controls.lines.clear();
          this.form.controls.lines.push(createInvoiceLineForm());
          this.form.reset({ quotationDate: today(), validUntil: addDays(today(), 30), description: '' });
          this.saving.set(false);
          this.load();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? 'Failed to create quotation.');
          this.saving.set(false);
        },
      });
  }

  protected change(quotation: Quotation, action: QuotationAction): void {
    this.service.changeQuotation(quotation.id, action).subscribe({
      next: () => {
        this.toastService.success(`Quotation ${quotation.number} updated.`);
        this.load();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to update quotation.'),
    });
  }

  protected async revise(quotation: Quotation): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: 'Revise quotation',
      message: `Issue revision ${quotation.revision + 1} of ${quotation.number} with the same lines, dated today and valid for 30 days? Revision ${quotation.revision} becomes Superseded.`,
      confirmLabel: 'Revise',
    });

    if (!confirmed) {
      return;
    }

    this.service.reviseQuotation(quotation.id, today(), addDays(today(), 30), crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('New revision drafted.');
        this.load();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to revise quotation.'),
    });
  }

  protected async convert(quotation: Quotation, acceptPricingChanges = false): Promise<void> {
    const needsWarehouse = quotation.lines.some((l) => l.itemId !== null);
    const warehouse = needsWarehouse ? (this.lookups.warehouseOptions().find((w) => w.id === this.shipFromWarehouseId()) ?? null) : null;

    if (needsWarehouse && !warehouse) {
      this.toastService.error('Choose the warehouse the order ships from first.');
      return;
    }

    if (!acceptPricingChanges) {
      const confirmed = await this.confirmDialogService.confirm({
        title: 'Convert to sales order',
        message: `Raise a draft sales order from ${quotation.number}${warehouse ? `, shipping from ${warehouse.label}` : ''}?`,
        confirmLabel: 'Convert',
      });

      if (!confirmed) {
        return;
      }
    }

    this.service
      .convertToOrder(quotation.id, { orderDate: today(), warehouseId: warehouse?.id ?? null, requestedDeliveryDate: null, acceptPricingChanges }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success('Sales order drafted from the quotation.');
          this.load();
        },
        error: async (err) => {
          if (!acceptPricingChanges && PRICING_CHANGED_CODES.includes(err?.error?.title)) {
            const accept = await this.confirmDialogService.confirm({
              title: 'Pricing has changed',
              message: `${err.error.detail} Convert anyway at today's pricing?`,
              confirmLabel: 'Accept New Pricing',
              variant: 'danger',
            });

            if (accept) {
              void this.convert(quotation, true);
            }

            return;
          }

          this.toastService.error(err?.error?.detail ?? 'Failed to convert quotation.');
        },
      });
  }

  private load(): void {
    this.service.listQuotations().subscribe((quotations) => this.quotations.set(quotations));
  }
}
