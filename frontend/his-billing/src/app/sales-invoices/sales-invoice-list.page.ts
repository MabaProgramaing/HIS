import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormArray, FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ConfirmDialogService, InputComponent, SelectComponent, ToastService, localDateKey } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { Account } from '../accounts/account.models';
import { AccountService } from '../accounts/account.service';
import { Currency } from '../currencies/currency.models';
import { Company, CompanyService } from '../shared/company.service';
import { CurrencyService } from '../currencies/currency.service';
import { Customer } from '../customers/customer.models';
import { CustomerService } from '../customers/customer.service';
import { FiscalPeriod, FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { Salesperson } from '../salespeople/salesperson.models';
import { SalespersonService } from '../salespeople/salesperson.service';
import { ItemLookupService } from '../price-lists/item-lookup.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import {
  InvoiceLinesEditorComponent,
  PickerOption,
  createInvoiceDiscountForm,
  createInvoiceLineForm,
  toInvoiceDiscountRequest,
  toInvoiceLineRequest,
} from '../shared/invoice-lines-editor.component';
import { CodeLookup, DiscountRuleSet } from '../discounts/discount.models';
import { DiscountService } from '../discounts/discount.service';
import { describeLineDiscount } from '../discounts/discount-labels';
import { distinctUntilChanged, map, of, switchMap } from 'rxjs';
import { TaxCode, TaxGroup } from '../tax/tax.models';
import { TaxService } from '../tax/tax.service';
import { CustomerCreditNote, SalesInvoice, SalesInvoiceLine, SalesInvoiceStatus } from './sales-invoice.models';
import { SalesInvoiceService } from './sales-invoice.service';
import { CreditBreachService } from '../credit/credit-breach.service';
import { SalesControlBreachService } from '../sales-controls/sales-control-breach.service';
import { Branch } from '../branches/branch.models';
import { BranchService } from '../branches/branch.service';

const ISO_DATE_PATTERN = /^\d{4}-\d{2}-\d{2}$/;

function today(): string {
  return localDateKey();
}

@Component({
  selector: 'his-billing-sales-invoice-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DecimalPipe,
    DialogModule,
    FormsModule,
    ReactiveFormsModule,
    BillingNavComponent,
    InvoiceLinesEditorComponent,
    InputComponent,
    SelectComponent,
    ButtonModule,
    CardModule,
    InputTextModule,
    SelectModule,
    TableModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="inv-page">
        <header class="inv-page__header">
          <div>
            <h1>{{ 'salesInvoices.title' | translate }}</h1>
            <p class="inv-page__subtitle">{{ 'salesInvoices.subtitle' | translate }}</p>
          </div>
          <p-button [label]="'salesInvoices.newInvoice' | translate" icon="pi pi-plus" [disabled]="selectedCustomerId() === null" (onClick)="saveDialogOpen.set(true)" />
        </header>

        <p-card [header]="'salesInvoices.contextTitle' | translate">
          <p class="inv-page__subtitle">{{ 'salesInvoices.contextHint' | translate }}</p>
          <div [formGroup]="form" class="inv-page__form">
            <div class="inv-page__row">
              <gl-select [label]="'common.customer' | translate" [required]="true" formControlName="customerId" [options]="customerOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [placeholder]="'salesInvoices.selectCustomer' | translate" />
              <gl-select [label]="'salesInvoices.fiscalYear' | translate" [required]="true" [options]="fiscalYears()" optionLabel="name" optionValue="id" [placeholder]="'salesInvoices.selectFiscalYear' | translate" [ngModel]="selectedFiscalYearId()" (ngModelChange)="onFiscalYearChange($event)" [ngModelOptions]="{ standalone: true }" />
              <gl-select [label]="'salesInvoices.fiscalPeriod' | translate" [required]="true" formControlName="fiscalPeriodId" [options]="fiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'salesInvoices.selectPeriod' | translate" />
            </div>
          </div>
        </p-card>

        <p-dialog [header]="'salesInvoices.newInvoice' | translate" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(64rem, 95vw)' }">
          <form [formGroup]="form" (ngSubmit)="save()" class="inv-page__form">
            <div class="inv-page__row">
              <gl-input [label]="'salesInvoices.invoiceDate' | translate" type="date" [required]="true" formControlName="invoiceDate" />
              <gl-input [label]="'common.description' | translate" formControlName="description" />
            </div>
            <div class="inv-page__row">
              <gl-select [label]="'salesInvoices.contract' | translate" formControlName="contractId" [options]="contractOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" [placeholder]="'common.none' | translate" />
            </div>
            <div class="inv-page__row">
              <gl-select [label]="'salesInvoices.receivableAccount' | translate" formControlName="receivableAccountId" [options]="accountOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" [placeholder]="'salesInvoices.usePostingRule' | translate" />
              <gl-select [label]="'salesInvoices.revenueAccount' | translate" formControlName="revenueAccountId" [options]="accountOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" [placeholder]="'salesInvoices.usePostingRule' | translate" />
              <gl-select [label]="'salesInvoices.outputTaxAccount' | translate" formControlName="taxAccountId" [options]="accountOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" [placeholder]="'salesInvoices.usePostingRule' | translate" />
            </div>
            <div class="inv-page__row">
              <gl-select [label]="'common.currency' | translate" formControlName="currencyCode" [options]="currencyOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" [placeholder]="customerCurrencyPlaceholder()" />
              <gl-input [label]="'salesInvoices.exchangeRate' | translate" type="number" formControlName="exchangeRate" [placeholder]="'salesInvoices.recordedRate' | translate" />
              @if (activeCompanies().length > 0) {
                <gl-select [label]="'salesInvoices.company' | translate" formControlName="companyId" [options]="companyOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" [placeholder]="'salesInvoices.noCompany' | translate" />
                <gl-select [label]="'common.branch' | translate" formControlName="branchId" [options]="branchOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" [placeholder]="'salesInvoices.noBranch' | translate" />
              }
            </div>

            <his-billing-invoice-lines-editor
              [lines]="form.controls.lines"
              [invoiceDiscount]="form.controls.invoiceDiscount"
              [discountRuleSets]="discountRuleSets()"
              [items]="itemOptions()"
              [accounts]="accountOptions()"
              [taxCodes]="taxCodes()"
              [taxGroups]="taxGroups()"
              [accountLabel]="'salesInvoices.revenueAccount' | translate"
            />

            <div class="inv-page__form-actions">
              <p-button type="submit" [loading]="creating()" [disabled]="form.invalid" [label]="'salesInvoices.createDraft' | translate" />
            </div>
          </form>
        </p-dialog>

        @if (creditableInvoices().length > 0) {
          <p-card [header]="'salesInvoices.creditNote.title' | translate">
            <p class="inv-page__subtitle">{{ 'salesInvoices.creditNote.subtitle' | translate }}</p>
            <div class="billing-actions-row">
              <p-button [label]="'salesInvoices.creditNote.issue' | translate" icon="pi pi-plus" (onClick)="issueCreditNoteDialogOpen.set(true)" />
            </div>
            <p-dialog [header]="'salesInvoices.creditNote.issue' | translate" [modal]="true" [(visible)]="issueCreditNoteDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form [formGroup]="creditNoteForm" (ngSubmit)="issueCreditNote()" class="inv-page__form">
              <div class="inv-page__row">
                <label class="inv-page__field">
                  {{ 'salesInvoices.creditNote.invoice' | translate }} <span class="inv-page__required" aria-hidden="true">*</span>
                  <p-select formControlName="invoiceId" [options]="creditableInvoices()" optionLabel="number" optionValue="id" [placeholder]="'salesInvoices.creditNote.selectInvoice' | translate">
                    <ng-template #selectedItem let-selected>{{ creditableInvoiceLabel(selected) }}</ng-template>
                    <ng-template #item let-option>{{ creditableInvoiceLabel(option) }}</ng-template>
                  </p-select>
                </label>
                <label class="inv-page__field">
                  {{ 'common.amount' | translate }} <span class="inv-page__required" aria-hidden="true">*</span>
                  <input pInputText type="number" min="0.01" step="0.01" formControlName="amount" />
                </label>
              </div>
              <label class="inv-page__field">
                {{ 'common.description' | translate }}
                <input pInputText formControlName="description" />
              </label>
              <div class="inv-page__form-actions">
                <p-button type="submit" [loading]="issuingCreditNote()" [disabled]="creditNoteForm.invalid" [label]="'salesInvoices.creditNote.issue' | translate" severity="secondary" />
              </div>
            </form>
            </p-dialog>

            @if (selectedInvoiceCreditNotes().length > 0) {
              <table class="inv-page__credit-notes">
                <thead>
                  <tr>
                    <th>{{ 'salesInvoices.number' | translate }}</th>
                    <th>{{ 'common.date' | translate }}</th>
                    <th>{{ 'common.amount' | translate }}</th>
                    <th>{{ 'salesInvoices.creditNote.ofWhichTax' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th></th>
                  </tr>
                </thead>
                <tbody>
                  @for (note of selectedInvoiceCreditNotes(); track note.id) {
                    <tr>
                      <td>{{ note.number }}</td>
                      <td>{{ note.creditNoteDate }}</td>
                      <td>{{ note.amount | number: '1.2-2' }}</td>
                      <td>{{ note.taxAmount | number: '1.2-2' }}</td>
                      <td><p-tag [severity]="note.status === 'Posted' ? 'success' : 'danger'" [value]="('salesInvoices.creditNoteStatus.' + note.status) | translate" /></td>
                      <td>
                        @if (note.status === 'Posted') {
                          <p-button severity="danger" [text]="true" [label]="'common.cancel' | translate" (onClick)="cancelCreditNote(note)" />
                        }
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            }
          </p-card>
        }

        <p-card [header]="'salesInvoices.invoices' | translate">
          @if (invoices().length === 0) {
            <div class="inv-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-file" aria-hidden="true"></i></span>
              <p class="billing-empty__title">{{ 'salesInvoices.emptyTitle' | translate }}</p>
              <p class="billing-empty__subtitle">{{ 'salesInvoices.emptySubtitle' | translate }}</p>
            </div>
          } @else {
            <p-table [value]="invoices()" dataKey="id" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th class="inv-page__toggle-col"><span class="inv-page__sr-only">{{ 'salesInvoices.lines' | translate }}</span></th>
                  <th>{{ 'salesInvoices.number' | translate }}</th>
                  <th>{{ 'common.customer' | translate }}</th>
                  <th>{{ 'common.date' | translate }}</th>
                  <th>{{ 'salesInvoices.company' | translate }}</th>
                  <th>{{ 'common.currency' | translate }}</th>
                  <th>{{ 'salesInvoices.net' | translate }}</th>
                  <th>{{ 'salesInvoices.tax' | translate }}</th>
                  <th>{{ 'common.total' | translate }}</th>
                  <th>{{ 'common.balance' | translate }}</th>
                  <th>{{ 'salesInvoices.baseBalance' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
                  <th>{{ 'salesInvoices.salesperson' | translate }}</th>
                  <th class="inv-page__actions-col">{{ 'common.actions' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-invoice let-expanded="expanded">
                <tr>
                  <td class="inv-page__toggle-col">
                    <p-button type="button" [pRowToggler]="invoice" [text]="true" [rounded]="true" [icon]="expanded ? 'pi pi-chevron-down' : 'pi pi-chevron-right'" [ariaLabel]="expanded ? ('salesInvoices.hideLines' | translate: { number: invoice.number }) : ('salesInvoices.showLines' | translate: { number: invoice.number })" />
                  </td>
                  <td class="inv-page__number">{{ invoice.number }}</td>
                  <td>{{ invoice.customerCode }} -- {{ invoice.customerName }}</td>
                  <td>{{ invoice.invoiceDate }}</td>
                  <td>{{ companyCode(invoice.companyId) }}</td>
                  <td>{{ currencyLabel(invoice) }}</td>
                  <td>{{ invoice.subtotal - invoice.discountTotal | number: '1.2-2' }}</td>
                  <td>{{ invoice.taxTotal | number: '1.2-2' }}</td>
                  <td>{{ invoice.amount | number: '1.2-2' }}</td>
                  <td>{{ invoice.balance | number: '1.2-2' }}</td>
                  <td>{{ invoice.baseBalance === null ? '--' : (invoice.baseBalance | number: '1.2-2') }}</td>
                  <td><p-tag [severity]="statusSeverity(invoice.status)" [value]="('salesInvoices.status.' + invoice.status) | translate" /></td>
                  <td>
                    <p-select
                      [options]="salespeople()"
                      optionLabel="code"
                      optionValue="id"
                      [placeholder]="'salesInvoices.unassigned' | translate"
                      [showClear]="true"
                      [ngModel]="invoice.salespersonId"
                      (ngModelChange)="assignSalesperson(invoice, $event)"
                      [ngModelOptions]="{ standalone: true }"
                    />
                  </td>
                  <td class="inv-page__actions-col">
                    @if (invoice.status === 'Draft') {
                      <p-button severity="secondary" [text]="true" [label]="'common.post' | translate" (onClick)="post(invoice)" />
                      <p-button severity="danger" [text]="true" [label]="'common.cancel' | translate" (onClick)="cancelInvoice(invoice)" />
                    }
                    @if (invoice.status === 'Posted') {
                      <p-button severity="danger" [text]="true" [label]="'common.void' | translate" (onClick)="voidInvoice(invoice)" />
                    }
                  </td>
                </tr>
              </ng-template>
              <ng-template #expandedrow let-invoice>
                <tr>
                  <td colspan="14">
                    <table class="inv-page__lines">
                      <thead>
                        <tr>
                          <th>#</th>
                          <th>{{ 'salesInvoices.itemDescription' | translate }}</th>
                          <th>{{ 'salesInvoices.qty' | translate }}</th>
                          <th>{{ 'salesInvoices.unitPrice' | translate }}</th>
                          <th>{{ 'salesInvoices.discount' | translate }}</th>
                          <th>{{ 'salesInvoices.net' | translate }}</th>
                          <th>{{ 'common.account' | translate }}</th>
                          <th>{{ 'salesInvoices.tax' | translate }}</th>
                          <th>{{ 'salesInvoices.lineTotal' | translate }}</th>
                        </tr>
                      </thead>
                      <tbody>
                        @for (line of invoice.lines; track line.id) {
                          <tr>
                            <td>{{ line.lineNumber }}</td>
                            <td>{{ lineLabel(line) }}</td>
                            <td>{{ line.quantity | number: '1.0-4' }}</td>
                            <td>{{ line.unitPrice | number: '1.2-4' }}</td>
                            <td>
                              {{ line.discountAmount | number: '1.2-2' }}
                              @if (line.discountAmount > 0) {
                                <small class="inv-page__discount-source">{{ discountLabel(line) }}</small>
                              }
                            </td>
                            <td>{{ line.netAmount | number: '1.2-2' }}</td>
                            <td>{{ accountCode(line.revenueAccountId) }}</td>
                            <td>{{ taxLabel(line.taxCodeId, line.taxGroupId) }} {{ line.taxAmount | number: '1.2-2' }}</td>
                            <td>{{ line.lineTotal | number: '1.2-2' }}</td>
                          </tr>
                        }
                      </tbody>
                    </table>
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </p-card>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './sales-invoice-list.page.scss',
})
export class SalesInvoiceListPage {
  private readonly salesInvoiceService = inject(SalesInvoiceService);
  private readonly customerService = inject(CustomerService);
  private readonly currencyService = inject(CurrencyService);
  private readonly companyService = inject(CompanyService);
  private readonly accountService = inject(AccountService);
  private readonly fiscalYearService = inject(FiscalYearService);
  private readonly salespersonService = inject(SalespersonService);
  private readonly taxService = inject(TaxService);
  private readonly discountService = inject(DiscountService);
  private readonly itemLookupService = inject(ItemLookupService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly creditBreach = inject(CreditBreachService);
  private readonly salesControlBreach = inject(SalesControlBreachService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly invoices = signal<SalesInvoice[]>([]);
  protected readonly customers = signal<Customer[]>([]);
  protected readonly currencies = signal<Currency[]>([]);
  protected readonly companies = signal<Company[]>([]);
  protected readonly activeCompanies = computed(() => this.companies().filter((c) => c.isActive));
  protected readonly companyOptions = computed<PickerOption[]>(() => this.activeCompanies().map((c) => ({ id: c.id, label: `${c.code} -- ${c.name}` })));
  private readonly branches = signal<Branch[]>([]);
  protected readonly branchOptions = computed<PickerOption[]>(() => this.branches().map((b) => ({ id: b.id, label: `${b.code} -- ${b.name}` })));
  protected readonly issueCreditNoteDialogOpen = signal(false);
  protected readonly saveDialogOpen = signal(false);
  protected readonly selectedCustomerId = signal<string | null>(null);
  protected readonly accounts = signal<Account[]>([]);
  protected readonly salespeople = signal<Salesperson[]>([]);
  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly fiscalPeriods = signal<FiscalPeriod[]>([]);
  protected readonly selectedFiscalYearId = signal<string | null>(null);
  protected readonly creating = signal(false);

  protected readonly taxCodes = signal<TaxCode[]>([]);
  protected readonly taxGroups = signal<TaxGroup[]>([]);
  protected readonly itemOptions = signal<PickerOption[]>([]);
  protected readonly contracts = signal<CodeLookup[]>([]);
  protected readonly discountRuleSets = signal<DiscountRuleSet[]>([]);
  protected readonly discountLabel = (line: SalesInvoiceLine): string =>
    describeLineDiscount(line, (key) => this.translate.instant(key));

  protected readonly contractOptions = computed<PickerOption[]>(() => this.contracts().map((c) => ({ id: c.id, label: `${c.code} -- ${c.name}` })));

  protected readonly accountOptions = computed<PickerOption[]>(() =>
    this.accounts()
      .filter((a) => a.isPostingAccount)
      .map((a) => ({ id: a.id, label: `${a.code} -- ${a.name}` })),
  );
  protected readonly customerOptions = computed<PickerOption[]>(() => this.customers().map((c) => ({ id: c.id, label: `${c.code} -- ${c.name}` })));
  protected readonly currencyOptions = computed<PickerOption[]>(() => this.currencies().map((c) => ({ id: c.code, label: `${c.code} -- ${c.name}` })));
  private readonly baseCurrencyCode = computed(() => this.currencies().find((c) => c.isBaseCurrency)?.code ?? '');
  /** Left empty, the invoice is drafted in the customer's own currency, else the base currency. */
  protected readonly customerCurrencyPlaceholder = computed(() => {
    this.translate.currentLang();
    const customer = this.customers().find((c) => c.id === this.selectedCustomerId());
    return this.translate.instant('salesInvoices.customerCurrency', { code: customer?.currencyCode ?? this.baseCurrencyCode() });
  });
  protected readonly creditableInvoices = computed(() =>
    this.invoices().filter((i) => i.status === 'Posted' || i.status === 'PartiallyPaid'),
  );

  protected readonly issuingCreditNote = signal(false);
  protected readonly selectedInvoiceCreditNotes = signal<CustomerCreditNote[]>([]);

  protected readonly creditNoteForm = this.formBuilder.nonNullable.group({
    invoiceId: [null as string | null, Validators.required],
    amount: [null as number | null, [Validators.required, Validators.min(0.01)]],
    description: [''],
  });

  protected readonly form = this.formBuilder.nonNullable.group({
    customerId: [null as string | null, Validators.required],
    fiscalPeriodId: [null as string | null, Validators.required],
    invoiceDate: [today(), [Validators.required, Validators.pattern(ISO_DATE_PATTERN)]],
    receivableAccountId: [null as string | null],
    revenueAccountId: [null as string | null],
    taxAccountId: [null as string | null],
    description: [''],
    contractId: [null as string | null],
    currencyCode: [null as string | null],
    companyId: [null as string | null],
    branchId: [null as string | null],
    exchangeRate: [null as number | null, Validators.min(0.00000001)],
    lines: new FormArray([createInvoiceLineForm()], Validators.minLength(1)),
    invoiceDiscount: createInvoiceDiscountForm(),
  });

  constructor() {
    inject(BranchService).list().subscribe((branches) => this.branches.set(branches));
    this.loadInvoices();
    this.customerService.list(false).subscribe((customers) => this.customers.set(customers));
    this.currencyService.list(false).subscribe((currencies) => this.currencies.set(currencies));
    this.companyService.list(true).subscribe((companies) => this.companies.set(companies));
    this.form.controls.customerId.valueChanges.pipe(takeUntilDestroyed()).subscribe((id) => this.selectedCustomerId.set(id));
    this.accountService.list(false).subscribe((accounts) => this.accounts.set(accounts));
    this.fiscalYearService.list().subscribe((years) => this.fiscalYears.set(years));
    this.salespersonService.list(false).subscribe((salespeople) => this.salespeople.set(salespeople));
    this.taxService.listCodes().subscribe((codes) => this.taxCodes.set(codes));
    this.taxService.listGroups().subscribe((groups) => this.taxGroups.set(groups));
    this.itemLookupService.list().subscribe((page) => this.itemOptions.set(page.items.map((i) => ({ id: i.id, label: `${i.code} -- ${i.name}` }))));

    this.creditNoteForm.controls.invoiceId.valueChanges.subscribe((invoiceId) => this.loadCreditNotesFor(invoiceId));
    this.discountService.listContracts().subscribe((contracts) => this.contracts.set(contracts));

    // The discount pickers only offer what could apply to this customer, contract and date.
    this.form.valueChanges
      .pipe(
        map(() => this.form.getRawValue()),
        map(({ customerId, contractId, invoiceDate }) => ({ customerId, contractId, invoiceDate })),
        distinctUntilChanged((a, b) => a.customerId === b.customerId && a.contractId === b.contractId && a.invoiceDate === b.invoiceDate),
        switchMap(({ customerId, contractId, invoiceDate }) =>
          customerId && ISO_DATE_PATTERN.test(invoiceDate)
            ? this.discountService.listRuleSets({ direction: 'Sales', applicableOn: invoiceDate, customerId, contractId: contractId ?? undefined })
            : of([]),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((sets) => this.discountRuleSets.set(sets));
  }

  protected assignSalesperson(invoice: SalesInvoice, salespersonId: string | null): void {
    this.salesInvoiceService.assignSalesperson(invoice.id, salespersonId).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(salespersonId ? 'salesInvoices.salespersonAssigned' : 'salesInvoices.salespersonCleared'));
        this.loadInvoices();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('salesInvoices.assignFailed')),
    });
  }

  private loadCreditNotesFor(invoiceId: string | null): void {
    if (invoiceId === null) {
      this.selectedInvoiceCreditNotes.set([]);
      return;
    }

    this.salesInvoiceService.listCreditNotes(invoiceId).subscribe((notes) => this.selectedInvoiceCreditNotes.set(notes));
  }

  protected accountCode(accountId: string): string {
    return this.accounts().find((a) => a.id === accountId)?.code ?? '';
  }

  protected taxLabel(taxCodeId: string | null, taxGroupId: string | null): string {
    if (taxCodeId) return this.taxCodes().find((c) => c.id === taxCodeId)?.code ?? '';
    if (taxGroupId) return this.taxGroups().find((g) => g.id === taxGroupId)?.code ?? '';
    return '';
  }

  protected lineLabel(line: SalesInvoiceLine): string {
    const item = line.itemCode ? `${line.itemCode} -- ${line.itemName}` : '';
    return [item, line.description].filter(Boolean).join(': ');
  }

  protected creditableInvoiceLabel(invoice: SalesInvoice | undefined): string {
    return invoice
      ? this.translate.instant('salesInvoices.creditNote.invoiceOption', { number: invoice.number, balance: invoice.balance.toFixed(2), currency: invoice.currencyCode ?? this.baseCurrencyCode() })
      : '';
  }

  protected companyCode(companyId: string | null): string {
    return companyId === null ? '--' : (this.companies().find((c) => c.id === companyId)?.code ?? '?');
  }

  /** The invoice's currency, and for a foreign one the rate it was booked at. */
  protected currencyLabel(invoice: SalesInvoice): string {
    const code = invoice.currencyCode ?? this.baseCurrencyCode();
    return invoice.exchangeRateSource === null ? code : `${code} @ ${invoice.exchangeRate}`;
  }

  protected statusSeverity(status: SalesInvoiceStatus): 'secondary' | 'success' | 'info' | 'warn' | 'danger' {
    if (status === 'Draft') return 'secondary';
    if (status === 'Posted') return 'success';
    if (status === 'Paid') return 'info';
    if (status === 'PartiallyPaid') return 'warn';
    return 'danger';
  }

  protected onFiscalYearChange(fiscalYearId: string | null): void {
    this.selectedFiscalYearId.set(fiscalYearId);
    this.form.patchValue({ fiscalPeriodId: null });

    if (fiscalYearId) {
      this.fiscalYearService.listPeriods(fiscalYearId).subscribe((periods) => this.fiscalPeriods.set(periods));
    } else {
      this.fiscalPeriods.set([]);
    }
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (value.customerId === null || value.fiscalPeriodId === null) {
      return;
    }

    this.creating.set(true);

    this.salesInvoiceService
      .create(
        {
          customerId: value.customerId,
          fiscalPeriodId: value.fiscalPeriodId,
          invoiceDate: value.invoiceDate,
          receivableAccountId: value.receivableAccountId,
          revenueAccountId: value.revenueAccountId,
          taxAccountId: value.taxAccountId,
          description: value.description || null,
          contractId: value.contractId,
          currencyCode: value.currencyCode,
          exchangeRate: value.exchangeRate ? Number(value.exchangeRate) : null,
          companyId: value.companyId,
          branchId: value.branchId,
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
          this.toastService.success(this.translate.instant('salesInvoices.created'));
          this.form.controls.lines.clear();
          this.form.controls.lines.push(createInvoiceLineForm());
          this.form.reset({ invoiceDate: today(), description: '' });
          this.creating.set(false);
          this.loadInvoices();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('salesInvoices.createFailed'));
          this.creating.set(false);
        },
      });
  }

  protected post(invoice: SalesInvoice): void {
    this.salesInvoiceService.post(invoice.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('salesInvoices.posted'));
        this.loadInvoices();
      },
      error: async (err) => {
        const handled =
          (await this.creditBreach.resolve(err, 'SalesInvoice', invoice.id, () => this.salesInvoiceService.post(invoice.id, true), () => this.loadInvoices())) ||
          (await this.salesControlBreach.resolve(
            err, 'SalesInvoice', invoice.id, () => this.salesInvoiceService.post(invoice.id, false, true), () => this.loadInvoices()));

        if (!handled) {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('salesInvoices.postFailed'));
        }
      },
    });
  }

  protected async voidInvoice(invoice: SalesInvoice): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('salesInvoices.voidTitle'),
      message: this.translate.instant('salesInvoices.voidMessage', { number: invoice.number }),
      confirmLabel: this.translate.instant('common.void'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.salesInvoiceService.void(invoice.id, today()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('salesInvoices.voided'));
        this.loadInvoices();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('salesInvoices.voidFailed')),
    });
  }

  protected async cancelInvoice(invoice: SalesInvoice): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('salesInvoices.cancelTitle'),
      message: this.translate.instant('salesInvoices.cancelMessage', { number: invoice.number }),
      confirmLabel: this.translate.instant('salesInvoices.cancelConfirm'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.salesInvoiceService.cancel(invoice.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('salesInvoices.cancelled'));
        this.loadInvoices();
      },
      error: () => this.toastService.error(this.translate.instant('salesInvoices.cancelFailed')),
    });
  }

  protected issueCreditNote(): void {
    const fiscalPeriodId = this.form.getRawValue().fiscalPeriodId;

    if (this.creditNoteForm.invalid || fiscalPeriodId === null) {
      return;
    }

    const value = this.creditNoteForm.getRawValue();

    if (value.invoiceId === null || value.amount === null) {
      return;
    }

    this.issuingCreditNote.set(true);

    this.salesInvoiceService
      .issueCreditNote(
        value.invoiceId,
        { amount: value.amount, fiscalPeriodId, entryDate: today(), description: value.description || null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.issueCreditNoteDialogOpen.set(false);
          this.toastService.success(this.translate.instant('salesInvoices.creditNote.issued'));
          this.creditNoteForm.reset({ invoiceId: null, amount: null, description: '' });
          this.issuingCreditNote.set(false);
          this.loadInvoices();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('salesInvoices.creditNote.issueFailed'));
          this.issuingCreditNote.set(false);
        },
      });
  }

  protected async cancelCreditNote(note: CustomerCreditNote): Promise<void> {
    const fiscalPeriodId = this.form.getRawValue().fiscalPeriodId;

    if (fiscalPeriodId === null) {
      this.toastService.error(this.translate.instant('salesInvoices.creditNote.selectPeriodFirst'));
      return;
    }

    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('salesInvoices.creditNote.cancelTitle'),
      message: this.translate.instant('salesInvoices.creditNote.cancelMessage', { number: note.number }),
      confirmLabel: this.translate.instant('salesInvoices.creditNote.cancelConfirm'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.salesInvoiceService
      .cancelCreditNote(note.id, { fiscalPeriodId, entryDate: today(), description: `Reversal of ${note.number}` }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('salesInvoices.creditNote.cancelled'));
          this.loadInvoices();
          this.loadCreditNotesFor(note.salesInvoiceId);
        },
        error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('salesInvoices.creditNote.cancelFailed')),
      });
  }

  private loadInvoices(): void {
    this.salesInvoiceService.list().subscribe((invoices) => this.invoices.set(invoices));
  }
}
