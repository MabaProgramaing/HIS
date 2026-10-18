import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormArray, FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ConfirmDialogService, InputComponent, SelectComponent, ToastService, type AppError, localDateKey } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { Account } from '../accounts/account.models';
import { AccountService } from '../accounts/account.service';
import { FiscalPeriod, FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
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
import { Currency } from '../currencies/currency.models';
import { Company, CompanyService } from '../shared/company.service';
import { CurrencyService } from '../currencies/currency.service';
import { Supplier } from '../suppliers/supplier.models';
import { SupplierService } from '../suppliers/supplier.service';
import { TaxCode, TaxGroup } from '../tax/tax.models';
import { TaxService } from '../tax/tax.service';
import {
  PurchaseInvoice,
  PurchaseInvoiceLine,
  PurchaseInvoiceStatus,
  PurchaseMatchOutcome,
  SupplierDebitNote,
  UnlinkedPurchaseInvoiceReference,
} from './purchase-invoice.models';
import { PurchaseInvoiceService } from './purchase-invoice.service';
import { Branch } from '../branches/branch.models';
import { BranchService } from '../branches/branch.service';

const ISO_DATE_PATTERN = /^\d{4}-\d{2}-\d{2}$/;

function today(): string {
  return localDateKey();
}

@Component({
  selector: 'his-billing-purchase-invoice-list-page',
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

      <div class="pinv-page">
        <header class="pinv-page__header">
          <div>
            <h1>{{ 'purchaseInvoices.title' | translate }}</h1>
            <p class="pinv-page__subtitle">{{ 'purchaseInvoices.subtitle' | translate }}</p>
          </div>
          <p-button [label]="'purchaseInvoices.newInvoice' | translate" icon="pi pi-plus" [disabled]="selectedSupplierId() === null" (onClick)="saveDialogOpen.set(true)" />
        </header>

        <p-card [header]="'purchaseInvoices.contextTitle' | translate">
          <p class="pinv-page__subtitle">{{ 'purchaseInvoices.contextHint' | translate }}</p>
          <div [formGroup]="form" class="pinv-page__form">
            <div class="pinv-page__row">
              <gl-select [label]="'common.supplier' | translate" [required]="true" formControlName="supplierId" [options]="supplierOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [placeholder]="'purchaseInvoices.selectSupplier' | translate" />
              <gl-select [label]="'purchaseInvoices.fiscalYear' | translate" [required]="true" [options]="fiscalYears()" optionLabel="name" optionValue="id" [placeholder]="'purchaseInvoices.selectFiscalYear' | translate" [ngModel]="selectedFiscalYearId()" (ngModelChange)="onFiscalYearChange($event)" [ngModelOptions]="{ standalone: true }" />
              <gl-select [label]="'purchaseInvoices.fiscalPeriod' | translate" [required]="true" formControlName="fiscalPeriodId" [options]="fiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'purchaseInvoices.selectPeriod' | translate" />
            </div>
          </div>
        </p-card>

        <p-dialog [header]="'purchaseInvoices.newInvoice' | translate" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(64rem, 95vw)' }">
          <form [formGroup]="form" (ngSubmit)="save()" class="pinv-page__form">
            <div class="pinv-page__row">
              <gl-input [label]="'purchaseInvoices.invoiceDate' | translate" type="date" [required]="true" formControlName="invoiceDate" />
              <div>
                <gl-input [label]="'purchaseInvoices.supplierInvoiceNo' | translate" formControlName="supplierInvoiceNumber" />
                <span class="pinv-page__hint">{{ 'purchaseInvoices.supplierInvoiceNoHint' | translate }}</span>
              </div>
            </div>
            <div class="pinv-page__row">
              <gl-input [label]="'common.description' | translate" formControlName="description" />
              <gl-select [label]="'purchaseInvoices.contract' | translate" formControlName="contractId" [options]="contractOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" [placeholder]="'common.none' | translate" />
            </div>
            <div class="pinv-page__row">
              <gl-select [label]="'purchaseInvoices.payableAccount' | translate" formControlName="payableAccountId" [options]="accountOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" [placeholder]="'purchaseInvoices.usePostingRule' | translate" />
              <gl-select [label]="'purchaseInvoices.expenseAccount' | translate" formControlName="expenseAccountId" [options]="accountOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" [placeholder]="'purchaseInvoices.usePostingRule' | translate" />
              <gl-select [label]="'purchaseInvoices.inputTaxAccount' | translate" formControlName="taxAccountId" [options]="accountOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" [placeholder]="'purchaseInvoices.usePostingRule' | translate" />
            </div>
            <div class="pinv-page__row">
              <gl-select [label]="'common.currency' | translate" formControlName="currencyCode" [options]="currencyOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" [placeholder]="supplierCurrencyPlaceholder()" />
              <gl-input [label]="'purchaseInvoices.exchangeRate' | translate" type="number" formControlName="exchangeRate" [placeholder]="'purchaseInvoices.recordedRatePlaceholder' | translate" />
              @if (activeCompanies().length > 0) {
                <gl-select [label]="'purchaseInvoices.company' | translate" formControlName="companyId" [options]="companyOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" [placeholder]="'purchaseInvoices.noCompany' | translate" />
                <gl-select [label]="'common.branch' | translate" formControlName="branchId" [options]="branchOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" [placeholder]="'purchaseInvoices.noBranch' | translate" />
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
              [accountLabel]="'purchaseInvoices.expenseAccount' | translate"
            />

            <div class="pinv-page__form-actions">
              <p-button type="submit" [loading]="creating()" [disabled]="form.invalid" [label]="'purchaseInvoices.createDraft' | translate" />
            </div>
          </form>
        </p-dialog>

        @if (debitableInvoices().length > 0) {
          <p-card [header]="'purchaseInvoices.debitNoteTitle' | translate">
            <p class="pinv-page__subtitle">{{ 'purchaseInvoices.debitNoteHint' | translate }}</p>
            <div class="billing-actions-row">
              <p-button [label]="'purchaseInvoices.issueDebitNote' | translate" icon="pi pi-plus" (onClick)="issueDebitNoteDialogOpen.set(true)" />
            </div>
            <p-dialog [header]="'purchaseInvoices.issueDebitNote' | translate" [modal]="true" [(visible)]="issueDebitNoteDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form [formGroup]="debitNoteForm" (ngSubmit)="issueDebitNote()" class="pinv-page__form">
              <div class="pinv-page__row">
                <label class="pinv-page__field">
                  {{ 'purchaseInvoices.invoice' | translate }} <span class="pinv-page__required" aria-hidden="true">*</span>
                  <p-select formControlName="invoiceId" [options]="debitableInvoices()" optionLabel="number" optionValue="id" [placeholder]="'purchaseInvoices.selectInvoice' | translate">
                    <ng-template #selectedItem let-selected>{{ debitableInvoiceLabel(selected) }}</ng-template>
                    <ng-template #item let-option>{{ debitableInvoiceLabel(option) }}</ng-template>
                  </p-select>
                </label>
                <label class="pinv-page__field">
                  {{ 'common.amount' | translate }} <span class="pinv-page__required" aria-hidden="true">*</span>
                  <input pInputText type="number" min="0.01" step="0.01" formControlName="amount" />
                </label>
              </div>
              <label class="pinv-page__field">
                {{ 'common.description' | translate }}
                <input pInputText formControlName="description" />
              </label>
              <div class="pinv-page__form-actions">
                <p-button type="submit" [loading]="issuingDebitNote()" [disabled]="debitNoteForm.invalid" [label]="'purchaseInvoices.issueDebitNote' | translate" severity="secondary" />
              </div>
            </form>
            </p-dialog>

            @if (selectedInvoiceDebitNotes().length > 0) {
              <table class="pinv-page__debit-notes">
                <thead>
                  <tr>
                    <th>{{ 'purchaseInvoices.col.number' | translate }}</th>
                    <th>{{ 'common.date' | translate }}</th>
                    <th>{{ 'common.amount' | translate }}</th>
                    <th>{{ 'purchaseInvoices.col.ofWhichTax' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th></th>
                  </tr>
                </thead>
                <tbody>
                  @for (note of selectedInvoiceDebitNotes(); track note.id) {
                    <tr>
                      <td>{{ note.number }}</td>
                      <td>{{ note.debitNoteDate }}</td>
                      <td>{{ note.amount | number: '1.2-2' }}</td>
                      <td>{{ note.taxAmount | number: '1.2-2' }}</td>
                      <td><p-tag [severity]="note.status === 'Posted' ? 'success' : 'danger'" [value]="('purchaseInvoices.debitNoteStatus.' + note.status) | translate" /></td>
                      <td>
                        @if (note.status === 'Posted') {
                          <p-button severity="danger" [text]="true" [label]="'common.cancel' | translate" (onClick)="cancelDebitNote(note)" />
                        }
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            }
          </p-card>
        }

        <p-card [header]="'purchaseInvoices.invoices' | translate">
          @if (invoices().length === 0) {
            <div class="pinv-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-file" aria-hidden="true"></i></span>
              <p class="billing-empty__title">{{ 'purchaseInvoices.empty' | translate }}</p>
              <p class="billing-empty__subtitle">{{ 'purchaseInvoices.emptyHint' | translate }}</p>
            </div>
          } @else {
            <p-table [value]="invoices()" dataKey="id" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th class="pinv-page__toggle-col"><span class="pinv-page__sr-only">{{ 'purchaseInvoices.col.lines' | translate }}</span></th>
                  <th>{{ 'purchaseInvoices.col.number' | translate }}</th>
                  <th>{{ 'purchaseInvoices.col.supplierInvNo' | translate }}</th>
                  <th>{{ 'common.supplier' | translate }}</th>
                  <th>{{ 'common.date' | translate }}</th>
                  <th>{{ 'purchaseInvoices.company' | translate }}</th>
                  <th>{{ 'common.currency' | translate }}</th>
                  <th>{{ 'purchaseInvoices.col.net' | translate }}</th>
                  <th>{{ 'purchaseInvoices.col.tax' | translate }}</th>
                  <th>{{ 'common.total' | translate }}</th>
                  <th>{{ 'common.balance' | translate }}</th>
                  <th>{{ 'purchaseInvoices.col.baseBalance' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
                  <th>{{ 'purchaseInvoices.col.goodsReceipt' | translate }}</th>
                  <th>{{ 'purchaseInvoices.col.match' | translate }}</th>
                  <th class="pinv-page__actions-col">{{ 'common.actions' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-invoice let-expanded="expanded">
                <tr>
                  <td class="pinv-page__toggle-col">
                    <p-button type="button" [pRowToggler]="invoice" [text]="true" [rounded]="true" [icon]="expanded ? 'pi pi-chevron-down' : 'pi pi-chevron-right'" [ariaLabel]="(expanded ? 'purchaseInvoices.hideLinesOf' : 'purchaseInvoices.showLinesOf') | translate: { number: invoice.number }" />
                  </td>
                  <td class="pinv-page__number">{{ invoice.number }}</td>
                  <td>{{ invoice.supplierInvoiceNumber ?? '—' }}</td>
                  <td>{{ invoice.supplierCode }} -- {{ invoice.supplierName }}</td>
                  <td>{{ invoice.invoiceDate }}</td>
                  <td>{{ companyCode(invoice.companyId) }}</td>
                  <td>{{ currencyLabel(invoice) }}</td>
                  <td>{{ invoice.subtotal - invoice.discountTotal | number: '1.2-2' }}</td>
                  <td>{{ invoice.taxTotal | number: '1.2-2' }}</td>
                  <td>{{ invoice.amount | number: '1.2-2' }}</td>
                  <td>{{ invoice.balance | number: '1.2-2' }}</td>
                  <td>{{ invoice.baseBalance === null ? '--' : (invoice.baseBalance | number: '1.2-2') }}</td>
                  <td><p-tag [severity]="statusSeverity(invoice.status)" [value]="('purchaseInvoices.status.' + invoice.status) | translate" /></td>
                  <td>
                    @if (invoice.purchaseInvoiceReferenceId) {
                      <p-tag severity="info" [value]="'purchaseInvoices.linked' | translate" />
                    } @else if (invoice.landedCostAllocationId) {
                      <p-tag severity="info" [value]="'purchaseInvoices.landedCost' | translate" [title]="'purchaseInvoices.landedCostTooltip' | translate" />
                    } @else if (invoice.status === 'Draft') {
                      <div class="pinv-page__goods-receipt-link">
                        <p-select
                          [options]="unlinkedGoodsReceipts()"
                          optionLabel="supplierInvoiceNumber"
                          optionValue="id"
                          [placeholder]="'purchaseInvoices.selectGoodsReceipt' | translate"
                          [ngModel]="selectedReferenceIdFor(invoice.id)"
                          (ngModelChange)="setReferenceSelection(invoice.id, $event)"
                          [ngModelOptions]="{ standalone: true }"
                        >
                          <ng-template #item let-option>{{ referenceLabel(option) }}</ng-template>
                        </p-select>
                        <p-button
                          [text]="true"
                          [label]="'purchaseInvoices.link' | translate"
                          [disabled]="!selectedReferenceIdFor(invoice.id)"
                          (onClick)="linkGoodsReceipt(invoice)"
                        />
                        <p-button
                          [text]="true"
                          severity="secondary"
                          [label]="'purchaseInvoices.linkLandedCost' | translate"
                          [title]="'purchaseInvoices.linkLandedCostTooltip' | translate"
                          (onClick)="linkLandedCost(invoice)"
                        />
                      </div>
                    } @else {
                      <span>—</span>
                    }
                  </td>
                  <td>
                    @if (invoice.matchOutcome === 'NotApplicable') {
                      <span>—</span>
                    } @else {
                      <p-tag
                        [severity]="matchSeverity(invoice.matchOutcome)"
                        [value]="('purchaseInvoices.matchOutcome.' + invoice.matchOutcome) | translate"
                        [title]="matchTooltip(invoice)"
                      />
                    }
                  </td>
                  <td class="pinv-page__actions-col">
                    @if (invoice.status === 'Draft') {
                      @if (invoice.matchOutcome === 'Variance') {
                        <p-button severity="warn" [text]="true" [label]="'purchaseInvoices.overrideMatch' | translate" (onClick)="openOverride(invoice)" />
                      }
                      <p-button
                        severity="secondary"
                        [text]="true"
                        [label]="'common.post' | translate"
                        [disabled]="invoice.matchOutcome === 'Variance'"
                        [title]="invoice.matchOutcome === 'Variance' ? ('purchaseInvoices.resolveVarianceFirst' | translate) : ''"
                        (onClick)="post(invoice)"
                      />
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
                  <td colspan="16">
                    <table class="pinv-page__lines">
                      <thead>
                        <tr>
                          <th>#</th>
                          <th>{{ 'purchaseInvoices.col.itemDescription' | translate }}</th>
                          <th>{{ 'purchaseInvoices.col.qty' | translate }}</th>
                          <th>{{ 'purchaseInvoices.col.unitPrice' | translate }}</th>
                          <th>{{ 'purchaseInvoices.col.discount' | translate }}</th>
                          <th>{{ 'purchaseInvoices.col.net' | translate }}</th>
                          <th>{{ 'common.account' | translate }}</th>
                          <th>{{ 'purchaseInvoices.col.tax' | translate }}</th>
                          <th>{{ 'purchaseInvoices.col.lineTotal' | translate }}</th>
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
                                <small class="pinv-page__discount-source">{{ discountLabel(line) }}</small>
                              }
                            </td>
                            <td>{{ line.netAmount | number: '1.2-2' }}</td>
                            <td>{{ accountCode(line.expenseAccountId) }}</td>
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

      <p-dialog
        [header]="'purchaseInvoices.override.title' | translate"
        [modal]="true"
        [visible]="overrideTarget() !== null"
        (visibleChange)="!$event && closeOverride()"
        [style]="{ width: '32rem' }"
      >
        @if (overrideTarget(); as target) {
          <p class="pinv-page__override-detail">{{ target.number }}: {{ target.matchDetail }}</p>
          <label class="pinv-page__field">
            <span>{{ 'purchaseInvoices.override.reason' | translate }} <span class="pinv-page__required">*</span></span>
            <textarea
              pInputText
              rows="3"
              maxlength="500"
              [value]="overrideReason()"
              (input)="overrideReason.set($any($event.target).value)"
            ></textarea>
          </label>
          <p class="pinv-page__override-note">
            {{ 'purchaseInvoices.override.note' | translate }}
          </p>
          <div class="pinv-page__form-actions">
            <p-button severity="secondary" [outlined]="true" [label]="'common.cancel' | translate" (onClick)="closeOverride()" />
            <p-button [label]="'purchaseInvoices.override.accept' | translate" [disabled]="!overrideReason().trim()" (onClick)="confirmOverride()" />
          </div>
        }
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './purchase-invoice-list.page.scss',
})
export class PurchaseInvoiceListPage {
  private readonly purchaseInvoiceService = inject(PurchaseInvoiceService);
  private readonly supplierService = inject(SupplierService);
  private readonly currencyService = inject(CurrencyService);
  private readonly companyService = inject(CompanyService);
  private readonly accountService = inject(AccountService);
  private readonly fiscalYearService = inject(FiscalYearService);
  private readonly taxService = inject(TaxService);
  private readonly discountService = inject(DiscountService);
  private readonly itemLookupService = inject(ItemLookupService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly invoices = signal<PurchaseInvoice[]>([]);
  protected readonly suppliers = signal<Supplier[]>([]);
  protected readonly currencies = signal<Currency[]>([]);
  protected readonly companies = signal<Company[]>([]);
  protected readonly activeCompanies = computed(() => this.companies().filter((c) => c.isActive));
  protected readonly companyOptions = computed<PickerOption[]>(() => this.activeCompanies().map((c) => ({ id: c.id, label: `${c.code} -- ${c.name}` })));
  private readonly branches = signal<Branch[]>([]);
  protected readonly branchOptions = computed<PickerOption[]>(() => this.branches().map((b) => ({ id: b.id, label: `${b.code} -- ${b.name}` })));
  protected readonly issueDebitNoteDialogOpen = signal(false);
  protected readonly saveDialogOpen = signal(false);
  protected readonly selectedSupplierId = signal<string | null>(null);
  protected readonly accounts = signal<Account[]>([]);
  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly fiscalPeriods = signal<FiscalPeriod[]>([]);
  protected readonly selectedFiscalYearId = signal<string | null>(null);
  protected readonly creating = signal(false);

  protected readonly taxCodes = signal<TaxCode[]>([]);
  protected readonly taxGroups = signal<TaxGroup[]>([]);
  protected readonly itemOptions = signal<PickerOption[]>([]);
  protected readonly contracts = signal<CodeLookup[]>([]);
  protected readonly discountRuleSets = signal<DiscountRuleSet[]>([]);
  protected readonly discountLabel = (line: PurchaseInvoiceLine): string => describeLineDiscount(line, (key) => this.translate.instant(key));

  protected readonly contractOptions = computed<PickerOption[]>(() => this.contracts().map((c) => ({ id: c.id, label: `${c.code} -- ${c.name}` })));

  protected readonly accountOptions = computed<PickerOption[]>(() =>
    this.accounts()
      .filter((a) => a.isPostingAccount)
      .map((a) => ({ id: a.id, label: `${a.code} -- ${a.name}` })),
  );
  protected readonly supplierOptions = computed<PickerOption[]>(() => this.suppliers().map((s) => ({ id: s.id, label: `${s.code} -- ${s.name}` })));
  protected readonly currencyOptions = computed<PickerOption[]>(() => this.currencies().map((c) => ({ id: c.code, label: `${c.code} -- ${c.name}` })));
  private readonly baseCurrencyCode = computed(() => this.currencies().find((c) => c.isBaseCurrency)?.code ?? '');
  /** Left empty, the invoice is drafted in the supplier's own currency, else the base currency. */
  protected readonly supplierCurrencyPlaceholder = computed(() => {
    this.translate.currentLang();
    const supplier = this.suppliers().find((s) => s.id === this.selectedSupplierId());
    return this.translate.instant('purchaseInvoices.supplierCurrencyPlaceholder', { code: supplier?.currencyCode ?? this.baseCurrencyCode() });
  });
  protected readonly debitableInvoices = computed(() =>
    this.invoices().filter((i) => i.status === 'Posted' || i.status === 'PartiallyPaid'),
  );

  protected readonly issuingDebitNote = signal(false);
  protected readonly selectedInvoiceDebitNotes = signal<SupplierDebitNote[]>([]);

  protected readonly unlinkedGoodsReceipts = signal<UnlinkedPurchaseInvoiceReference[]>([]);
  private readonly pendingReferenceSelections = signal<Record<string, string>>({});

  protected readonly overrideTarget = signal<PurchaseInvoice | null>(null);
  protected readonly overrideReason = signal('');

  protected readonly debitNoteForm = this.formBuilder.nonNullable.group({
    invoiceId: [null as string | null, Validators.required],
    amount: [null as number | null, [Validators.required, Validators.min(0.01)]],
    description: [''],
  });

  protected readonly form = this.formBuilder.nonNullable.group({
    supplierId: [null as string | null, Validators.required],
    fiscalPeriodId: [null as string | null, Validators.required],
    invoiceDate: [today(), [Validators.required, Validators.pattern(ISO_DATE_PATTERN)]],
    payableAccountId: [null as string | null],
    expenseAccountId: [null as string | null],
    taxAccountId: [null as string | null],
    supplierInvoiceNumber: ['', [Validators.maxLength(64)]],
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
    this.supplierService.list(false).subscribe((suppliers) => this.suppliers.set(suppliers));
    this.currencyService.list(false).subscribe((currencies) => this.currencies.set(currencies));
    this.companyService.list(true).subscribe((companies) => this.companies.set(companies));
    this.form.controls.supplierId.valueChanges.pipe(takeUntilDestroyed()).subscribe((id) => this.selectedSupplierId.set(id));
    this.accountService.list(false).subscribe((accounts) => this.accounts.set(accounts));
    this.fiscalYearService.list().subscribe((years) => this.fiscalYears.set(years));
    this.taxService.listCodes().subscribe((codes) => this.taxCodes.set(codes));
    this.taxService.listGroups().subscribe((groups) => this.taxGroups.set(groups));
    this.itemLookupService.list().subscribe((page) => this.itemOptions.set(page.items.map((i) => ({ id: i.id, label: `${i.code} -- ${i.name}` }))));
    this.loadUnlinkedGoodsReceipts();

    this.debitNoteForm.controls.invoiceId.valueChanges.subscribe((invoiceId) => this.loadDebitNotesFor(invoiceId));
    this.discountService.listContracts().subscribe((contracts) => this.contracts.set(contracts));

    // The discount pickers only offer what could apply to this supplier, contract and date.
    this.form.valueChanges
      .pipe(
        map(() => this.form.getRawValue()),
        map(({ supplierId, contractId, invoiceDate }) => ({ supplierId, contractId, invoiceDate })),
        distinctUntilChanged((a, b) => a.supplierId === b.supplierId && a.contractId === b.contractId && a.invoiceDate === b.invoiceDate),
        switchMap(({ supplierId, contractId, invoiceDate }) =>
          supplierId && ISO_DATE_PATTERN.test(invoiceDate)
            ? this.discountService.listRuleSets({ direction: 'Purchase', applicableOn: invoiceDate, supplierId, contractId: contractId ?? undefined })
            : of([]),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((sets) => this.discountRuleSets.set(sets));
  }

  protected referenceLabel(reference: UnlinkedPurchaseInvoiceReference | undefined): string {
    return reference
      ? `${reference.supplierInvoiceNumber} -- ${reference.invoicedAmount.toFixed(2)} (${this.translate.instant(`purchaseInvoices.matchStatus.${reference.matchStatus}`)})`
      : '';
  }

  protected selectedReferenceIdFor(invoiceId: string): string | null {
    return this.pendingReferenceSelections()[invoiceId] ?? null;
  }

  protected setReferenceSelection(invoiceId: string, referenceId: string | null): void {
    this.pendingReferenceSelections.update((selections) => ({ ...selections, [invoiceId]: referenceId ?? '' }));
  }

  /** Finds the posted landed cost whose open third-party charges from this supplier add up to the invoice, and links it. */
  protected linkLandedCost(invoice: PurchaseInvoice): void {
    this.purchaseInvoiceService.linkLandedCost(invoice.id, null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('purchaseInvoices.toast.landedCostLinked', { number: invoice.number }));
        this.loadInvoices();
      },
      error: (err: AppError) => this.toastService.error(err.detail),
    });
  }

  protected linkGoodsReceipt(invoice: PurchaseInvoice): void {
    const referenceId = this.selectedReferenceIdFor(invoice.id);

    if (!referenceId) {
      return;
    }

    this.purchaseInvoiceService.linkGoodsReceipt(invoice.id, { purchaseInvoiceReferenceId: referenceId }).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('purchaseInvoices.toast.goodsReceiptLinked'));
        this.pendingReferenceSelections.update((selections) => {
          const { [invoice.id]: _removed, ...rest } = selections;
          return rest;
        });
        this.loadInvoices();
        this.loadUnlinkedGoodsReceipts();
      },
      error: (err: AppError) => this.toastService.error(err.detail),
    });
  }

  private loadUnlinkedGoodsReceipts(): void {
    this.purchaseInvoiceService.listUnlinkedGoodsReceipts().subscribe((references) => this.unlinkedGoodsReceipts.set(references));
  }

  private loadDebitNotesFor(invoiceId: string | null): void {
    if (invoiceId === null) {
      this.selectedInvoiceDebitNotes.set([]);
      return;
    }

    this.purchaseInvoiceService.listDebitNotes(invoiceId).subscribe((notes) => this.selectedInvoiceDebitNotes.set(notes));
  }

  protected accountCode(accountId: string): string {
    return this.accounts().find((a) => a.id === accountId)?.code ?? '';
  }

  protected taxLabel(taxCodeId: string | null, taxGroupId: string | null): string {
    if (taxCodeId) return this.taxCodes().find((c) => c.id === taxCodeId)?.code ?? '';
    if (taxGroupId) return this.taxGroups().find((g) => g.id === taxGroupId)?.code ?? '';
    return '';
  }

  protected lineLabel(line: PurchaseInvoiceLine): string {
    const item = line.itemCode ? `${line.itemCode} -- ${line.itemName}` : '';
    return [item, line.description].filter(Boolean).join(': ');
  }

  protected debitableInvoiceLabel(invoice: PurchaseInvoice | undefined): string {
    return invoice
      ? this.translate.instant('purchaseInvoices.debitableInvoiceLabel', {
          number: invoice.number,
          balance: invoice.balance.toFixed(2),
          currency: invoice.currencyCode ?? this.baseCurrencyCode(),
        })
      : '';
  }

  protected companyCode(companyId: string | null): string {
    return companyId === null ? '--' : (this.companies().find((c) => c.id === companyId)?.code ?? '?');
  }

  /** The invoice's currency, and for a foreign one the rate it was booked at. */
  protected currencyLabel(invoice: PurchaseInvoice): string {
    const code = invoice.currencyCode ?? this.baseCurrencyCode();
    return invoice.exchangeRateSource === null ? code : `${code} @ ${invoice.exchangeRate}`;
  }

  protected statusSeverity(status: PurchaseInvoiceStatus): 'secondary' | 'success' | 'info' | 'warn' | 'danger' {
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

    if (value.supplierId === null || value.fiscalPeriodId === null) {
      return;
    }

    this.creating.set(true);

    this.purchaseInvoiceService
      .create(
        {
          supplierId: value.supplierId,
          fiscalPeriodId: value.fiscalPeriodId,
          invoiceDate: value.invoiceDate,
          payableAccountId: value.payableAccountId,
          expenseAccountId: value.expenseAccountId,
          taxAccountId: value.taxAccountId,
          description: value.description || null,
          supplierInvoiceNumber: value.supplierInvoiceNumber.trim() || null,
          contractId: value.contractId,
          currencyCode: value.currencyCode,
          exchangeRate: value.exchangeRate ? Number(value.exchangeRate) : null,
          companyId: value.companyId,
          branchId: value.branchId,
          ...toInvoiceDiscountRequest(value.invoiceDiscount),
          lines: value.lines.map((line) => {
            const { accountId, ...request } = toInvoiceLineRequest(line);
            return { ...request, expenseAccountId: accountId };
          }),
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.saveDialogOpen.set(false);
          this.toastService.success(this.translate.instant('purchaseInvoices.toast.created'));
          this.form.controls.lines.clear();
          this.form.controls.lines.push(createInvoiceLineForm());
          this.form.reset({ invoiceDate: today(), description: '', supplierInvoiceNumber: '' });
          this.creating.set(false);
          this.loadInvoices();
        },
        error: (err: AppError) => {
          this.toastService.error(err.detail);
          this.creating.set(false);
        },
      });
  }

  protected matchSeverity(outcome: PurchaseMatchOutcome): 'success' | 'danger' | 'warn' | 'secondary' {
    switch (outcome) {
      case 'Clean':
        return 'success';
      case 'Variance':
        return 'danger';
      case 'Overridden':
        return 'warn';
      default:
        return 'secondary';
    }
  }

  protected matchTooltip(invoice: PurchaseInvoice): string {
    if (invoice.matchOutcome === 'Overridden') {
      return this.translate
        .instant('purchaseInvoices.acceptedBy', { user: invoice.matchOverriddenBy, reason: invoice.matchOverrideReason, detail: invoice.matchDetail ?? '' })
        .trim();
    }

    return invoice.matchDetail ?? this.translate.instant('purchaseInvoices.matchCleanTooltip');
  }

  protected openOverride(invoice: PurchaseInvoice): void {
    this.overrideReason.set('');
    this.overrideTarget.set(invoice);
  }

  protected closeOverride(): void {
    this.overrideTarget.set(null);
  }

  protected confirmOverride(): void {
    const target = this.overrideTarget();
    const reason = this.overrideReason().trim();

    if (!target || !reason) {
      return;
    }

    this.purchaseInvoiceService.overrideMatch(target.id, { reason }).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('purchaseInvoices.toast.varianceAccepted'));
        this.closeOverride();
        this.loadInvoices();
      },
      error: (err: AppError) => this.toastService.error(err.detail),
    });
  }

  protected post(invoice: PurchaseInvoice): void {
    this.purchaseInvoiceService.post(invoice.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('purchaseInvoices.toast.posted'));
        this.loadInvoices();
      },
      error: (err: AppError) => this.toastService.error(err.detail),
    });
  }

  protected async voidInvoice(invoice: PurchaseInvoice): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('purchaseInvoices.confirmVoid.title'),
      message: this.translate.instant('purchaseInvoices.confirmVoid.message', { number: invoice.number }),
      confirmLabel: this.translate.instant('common.void'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.purchaseInvoiceService.void(invoice.id, today()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('purchaseInvoices.toast.voided'));
        this.loadInvoices();
      },
      error: (err: AppError) => this.toastService.error(err.detail),
    });
  }

  protected async cancelInvoice(invoice: PurchaseInvoice): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('purchaseInvoices.confirmCancel.title'),
      message: this.translate.instant('purchaseInvoices.confirmCancel.message', { number: invoice.number }),
      confirmLabel: this.translate.instant('purchaseInvoices.confirmCancel.confirm'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.purchaseInvoiceService.cancel(invoice.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('purchaseInvoices.toast.cancelled'));
        this.loadInvoices();
      },
      error: () => this.toastService.error(this.translate.instant('purchaseInvoices.toast.cancelFailed')),
    });
  }

  protected issueDebitNote(): void {
    const fiscalPeriodId = this.form.getRawValue().fiscalPeriodId;

    if (this.debitNoteForm.invalid || fiscalPeriodId === null) {
      return;
    }

    const value = this.debitNoteForm.getRawValue();

    if (value.invoiceId === null || value.amount === null) {
      return;
    }

    this.issuingDebitNote.set(true);

    this.purchaseInvoiceService
      .issueDebitNote(
        value.invoiceId,
        { amount: value.amount, fiscalPeriodId, entryDate: today(), description: value.description || null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.issueDebitNoteDialogOpen.set(false);
          this.toastService.success(this.translate.instant('purchaseInvoices.toast.debitNoteIssued'));
          this.debitNoteForm.reset({ invoiceId: null, amount: null, description: '' });
          this.issuingDebitNote.set(false);
          this.loadInvoices();
        },
        error: (err: AppError) => {
          this.toastService.error(err.detail);
          this.issuingDebitNote.set(false);
        },
      });
  }

  protected async cancelDebitNote(note: SupplierDebitNote): Promise<void> {
    const fiscalPeriodId = this.form.getRawValue().fiscalPeriodId;

    if (fiscalPeriodId === null) {
      this.toastService.error(this.translate.instant('purchaseInvoices.toast.selectPeriodFirst'));
      return;
    }

    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('purchaseInvoices.confirmCancelDebitNote.title'),
      message: this.translate.instant('purchaseInvoices.confirmCancelDebitNote.message', { number: note.number }),
      confirmLabel: this.translate.instant('purchaseInvoices.confirmCancelDebitNote.confirm'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.purchaseInvoiceService
      .cancelDebitNote(note.id, { fiscalPeriodId, entryDate: today(), description: `Reversal of ${note.number}` }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('purchaseInvoices.toast.debitNoteCancelled'));
          this.loadInvoices();
          this.loadDebitNotesFor(note.purchaseInvoiceId);
        },
        error: (err: AppError) => this.toastService.error(err.detail),
      });
  }

  private loadInvoices(): void {
    this.purchaseInvoiceService.list().subscribe((invoices) => this.invoices.set(invoices));
  }
}
