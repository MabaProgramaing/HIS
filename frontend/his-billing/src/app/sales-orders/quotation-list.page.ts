import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormArray, FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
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
import { DialogModule } from 'primeng/dialog';
import { TagModule } from 'primeng/tag';
import { Observable, catchError, distinctUntilChanged, map, of, switchMap } from 'rxjs';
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
import { PriceList } from '../price-lists/price-list.models';
import { PriceListService } from '../price-lists/price-list.service';
import { SalesOrderService } from './sales-order.service';
import { SalesDocumentLookups, addDays, today, ISO_DATE_PATTERN } from './sales-document-lookups';
import { CompanyService } from '../shared/company.service';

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
    DataTableCellDirective,
    DataTableComponent,
    DataTableExpansionDirective,
    DialogModule,
    FormsModule,
    ReactiveFormsModule,
    BillingNavComponent,
    InvoiceLinesEditorComponent,
    SalesDocumentLinesComponent,
    InputComponent,
    SelectComponent,
    ButtonModule,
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
        <p-dialog [header]="'salesOrders.quotations.newQuotation' | translate" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(64rem, 95vw)' }">
          <form [formGroup]="form" (ngSubmit)="save()" class="inv-page__form">
            <div class="inv-page__row">
              <gl-select [label]="'common.customer' | translate" [required]="true" formControlName="customerId" [options]="lookups.customerOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [placeholder]="'salesOrders.doc.selectCustomer' | translate" />
              @if (companyOptions().length > 0) {
                <gl-select [label]="'salesOrders.doc.company' | translate" formControlName="companyId" [options]="companyOptions()" optionLabel="label" optionValue="id" [showClear]="true" [placeholder]="'salesOrders.doc.warehouseCompany' | translate" />
              }
              <gl-input [label]="'salesOrders.quotations.quotationDate' | translate" type="date" [required]="true" formControlName="quotationDate" />
              <gl-input [label]="'salesOrders.quotations.validUntil' | translate" type="date" [required]="true" formControlName="validUntil" />
            </div>
            <div class="inv-page__row">
              <gl-select [label]="'salesOrders.doc.contract' | translate" formControlName="contractId" [options]="lookups.contractOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" [placeholder]="'common.none' | translate" />
              <gl-select [label]="'salesOrders.doc.salesperson' | translate" formControlName="salespersonId" [options]="lookups.salespersonOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" [placeholder]="'salesOrders.doc.unassigned' | translate" />
              <gl-input [label]="'common.description' | translate" formControlName="description" />
            </div>

            <div class="inv-page__row">
              <gl-select [label]="'salesOrders.doc.priceList' | translate" [options]="priceLists()" optionLabel="name" optionValue="id" [showClear]="true" [placeholder]="'salesOrders.doc.typePricesByHand' | translate" [ngModel]="priceListId()" (ngModelChange)="priceListId.set($event)" [ngModelOptions]="{ standalone: true }" />
            </div>

            <his-billing-invoice-lines-editor
              [lines]="form.controls.lines"
              [invoiceDiscount]="form.controls.invoiceDiscount"
              [discountRuleSets]="discountRuleSets()"
              [items]="lookups.itemOptions()"
              [accounts]="lookups.accountOptions()"
              [taxCodes]="lookups.taxCodes()"
              [taxGroups]="lookups.taxGroups()"
              [accountLabel]="'salesOrders.doc.revenueAccount' | translate"
              [priceLookup]="priceLookup"
            />

            <div class="inv-page__form-actions">
              <p-button type="submit" [loading]="saving()" [disabled]="form.invalid" [label]="'salesOrders.quotations.createDraft' | translate" />
            </div>
          </form>
        </p-dialog>

        <div class="inv-page__row">
          <gl-select [label]="'salesOrders.quotations.ordersShipFrom' | translate" [options]="lookups.warehouseOptions()" optionLabel="label" optionValue="id" [placeholder]="'salesOrders.quotations.warehouseForOrders' | translate" [ngModel]="shipFromWarehouseId()" (ngModelChange)="shipFromWarehouseId.set($event)" [ngModelOptions]="{ standalone: true }" />
        </div>

        <gl-data-table
          [items]="quotations()"
          [columns]="columns()"
          [lazy]="false"
          [rowKey]="'id'"
          [expandable]="true"
          [title]="'salesOrders.quotations.title' | translate"
          [description]="'salesOrders.quotations.subtitle' | translate"
          [rowActions]="rowActions()"
        >
          <p-button toolbar-actions [label]="'salesOrders.quotations.newQuotation' | translate" icon="pi pi-plus" (onClick)="saveDialogOpen.set(true)" />
          <ng-template glCell="status" let-quotation>
            <p-tag [severity]="statusSeverity(quotation.status)" [value]="('salesOrders.quotationStatus.' + quotation.status) | translate" />
          </ng-template>
          <ng-template glExpansion let-quotation>
            <his-billing-sales-document-lines [lines]="quotation.lines" [lookups]="lookups" />
          </ng-template>
        </gl-data-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../sales-invoices/sales-invoice-list.page.scss',
})
export class QuotationListPage {
  private readonly service = inject(SalesOrderService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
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
    const asOf = this.form.getRawValue().quotationDate;
    return priceListId && asOf
      ? this.priceListService.resolvePrice(priceListId, itemId, quantity, asOf).pipe(map((r) => r.price), catchError(() => of(null)))
      : of(null);
  };

  protected readonly quotations = signal<Quotation[]>([]);
  protected readonly discountRuleSets = this.lookups.discountRuleSets;
  protected readonly saving = signal(false);
  protected readonly todayIso = today();
  /** Where an order converted from a quotation ships its goods from. */
  protected readonly shipFromWarehouseId = signal<string | null>(null);

  protected readonly form = this.formBuilder.nonNullable.group({
    customerId: [null as string | null, Validators.required],
    companyId: [null as string | null],
    quotationDate: [today(), [Validators.required, Validators.pattern(ISO_DATE_PATTERN)]],
    validUntil: [addDays(today(), 30), [Validators.required, Validators.pattern(ISO_DATE_PATTERN)]],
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
        map(({ customerId, contractId, quotationDate }) => ({ customerId, contractId, date: quotationDate })),
        distinctUntilChanged((a, b) => a.customerId === b.customerId && a.contractId === b.contractId && a.date === b.date),
        switchMap((party) => (party.customerId && ISO_DATE_PATTERN.test(party.date) ? this.lookups.ruleSetsFor(party.customerId, party.contractId, party.date) : of([]))),
        takeUntilDestroyed(),
      )
      .subscribe((sets) => this.discountRuleSets.set(sets));
  }

  protected readonly columns = computed<DataTableColumn<Quotation>[]>(() => {
    this.translate.currentLang();
    return [
      {
        key: 'number',
        header: this.translate.instant('salesOrders.doc.number'),
        alwaysVisible: true,
        cell: (row) => `${row.number} ${this.translate.instant('salesOrders.quotations.rev', { revision: row.revision })}`,
      },
      { key: 'customer', header: this.translate.instant('common.customer'), cell: (row) => `${row.customerCode} -- ${row.customerName}` },
      { key: 'date', header: this.translate.instant('common.date'), cell: (row) => row.quotationDate },
      { key: 'validUntil', header: this.translate.instant('salesOrders.quotations.validUntil'), cell: (row) => row.validUntil },
      { key: 'total', header: this.translate.instant('common.total'), cell: (row) => row.total.toFixed(2) },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<Quotation>[]>(() => {
    this.translate.currentLang();
    return [
      { icon: 'pi pi-send', label: this.translate.instant('salesOrders.quotations.send'), visible: (row) => row.status === 'Draft', onClick: (row) => this.change(row, 'send') },
      {
        icon: 'pi pi-check',
        label: this.translate.instant('salesOrders.quotations.accept'),
        severity: 'success',
        visible: (row) => row.status === 'Sent',
        onClick: (row) => this.change(row, 'accept'),
      },
      {
        icon: 'pi pi-times',
        label: this.translate.instant('common.reject'),
        severity: 'danger',
        visible: (row) => row.status === 'Sent',
        onClick: (row) => this.change(row, 'reject'),
      },
      {
        icon: 'pi pi-clock',
        label: this.translate.instant('salesOrders.quotations.expire'),
        visible: (row) => row.status === 'Sent' && row.validUntil < this.todayIso,
        onClick: (row) => this.change(row, 'expire'),
      },
      {
        icon: 'pi pi-pencil',
        label: this.translate.instant('salesOrders.quotations.revise'),
        visible: (row) => row.status === 'Draft' || row.status === 'Sent' || row.status === 'Rejected' || row.status === 'Expired',
        onClick: (row) => this.revise(row),
      },
      {
        icon: 'pi pi-times',
        label: this.translate.instant('common.cancel'),
        severity: 'danger',
        visible: (row) => row.status === 'Draft' || row.status === 'PendingApproval',
        onClick: (row) => this.change(row, 'cancel'),
      },
      {
        icon: 'pi pi-arrow-right',
        label: this.translate.instant('salesOrders.quotations.convertToOrder'),
        severity: 'success',
        visible: (row) => row.status === 'Accepted',
        onClick: (row) => this.convert(row),
      },
    ];
  });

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
          companyId: value.companyId,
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
          this.saveDialogOpen.set(false);
          this.toastService.success(this.translate.instant('salesOrders.quotations.created'));
          this.form.controls.lines.clear();
          this.form.controls.lines.push(createInvoiceLineForm());
          this.form.reset({ quotationDate: today(), validUntil: addDays(today(), 30), description: '' });
          this.saving.set(false);
          this.load();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('salesOrders.quotations.createFailed'));
          this.saving.set(false);
        },
      });
  }

  protected change(quotation: Quotation, action: QuotationAction): void {
    this.service.changeQuotation(quotation.id, action).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('salesOrders.quotations.updated', { number: quotation.number }));
        this.load();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('salesOrders.quotations.updateFailed')),
    });
  }

  protected async revise(quotation: Quotation): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('salesOrders.quotations.reviseTitle'),
      message: this.translate.instant('salesOrders.quotations.reviseMessage', { next: quotation.revision + 1, number: quotation.number, revision: quotation.revision }),
      confirmLabel: this.translate.instant('salesOrders.quotations.revise'),
    });

    if (!confirmed) {
      return;
    }

    this.service.reviseQuotation(quotation.id, today(), addDays(today(), 30), crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('salesOrders.quotations.revised'));
        this.load();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('salesOrders.quotations.reviseFailed')),
    });
  }

  protected async convert(quotation: Quotation, acceptPricingChanges = false): Promise<void> {
    const needsWarehouse = quotation.lines.some((l) => l.itemId !== null);
    const warehouse = needsWarehouse ? (this.lookups.warehouseOptions().find((w) => w.id === this.shipFromWarehouseId()) ?? null) : null;

    if (needsWarehouse && !warehouse) {
      this.toastService.error(this.translate.instant('salesOrders.quotations.chooseWarehouseFirst'));
      return;
    }

    if (!acceptPricingChanges) {
      const confirmed = await this.confirmDialogService.confirm({
        title: this.translate.instant('salesOrders.quotations.convertTitle'),
        message: warehouse
          ? this.translate.instant('salesOrders.quotations.convertMessageFrom', { number: quotation.number, warehouse: warehouse.label })
          : this.translate.instant('salesOrders.quotations.convertMessage', { number: quotation.number }),
        confirmLabel: this.translate.instant('salesOrders.quotations.convert'),
      });

      if (!confirmed) {
        return;
      }
    }

    this.service
      .convertToOrder(quotation.id, { orderDate: today(), warehouseId: warehouse?.id ?? null, requestedDeliveryDate: null, acceptPricingChanges }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('salesOrders.quotations.converted'));
          this.load();
        },
        error: async (err) => {
          if (!acceptPricingChanges && PRICING_CHANGED_CODES.includes(err?.error?.title)) {
            const accept = await this.confirmDialogService.confirm({
              title: this.translate.instant('salesOrders.doc.pricingChangedTitle'),
              message: `${err.error.detail} ${this.translate.instant('salesOrders.doc.convertAnyway')}`,
              confirmLabel: this.translate.instant('salesOrders.doc.acceptNewPricing'),
              variant: 'danger',
            });

            if (accept) {
              void this.convert(quotation, true);
            }

            return;
          }

          this.toastService.error(err?.error?.detail ?? this.translate.instant('salesOrders.quotations.convertFailed'));
        },
      });
  }

  private load(): void {
    this.service.listQuotations().subscribe((quotations) => this.quotations.set(quotations));
  }
}
