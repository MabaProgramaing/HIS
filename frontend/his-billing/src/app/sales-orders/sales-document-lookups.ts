import { Injectable, computed, inject, signal } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { Account } from '../accounts/account.models';
import { AccountService } from '../accounts/account.service';
import { Customer } from '../customers/customer.models';
import { CustomerService } from '../customers/customer.service';
import { CodeLookup, DiscountRuleSet } from '../discounts/discount.models';
import { DiscountService } from '../discounts/discount.service';
import { FiscalPeriod, FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { ItemLookupService } from '../price-lists/item-lookup.service';
import { Salesperson } from '../salespeople/salesperson.models';
import { SalespersonService } from '../salespeople/salesperson.service';
import { PickerOption } from '../shared/invoice-lines-editor.component';
import { TaxCode, TaxGroup } from '../tax/tax.models';
import { TaxService } from '../tax/tax.service';
import { WarehouseLookup } from './sales-order.models';
import { SalesOrderService } from './sales-order.service';
import { localDateKey } from '@greenland/his-shared';

export const ISO_DATE_PATTERN = /^\d{4}-\d{2}-\d{2}$/;

export function today(): string {
  return localDateKey();
}

export function addDays(isoDate: string, days: number): string {
  const date = new Date(`${isoDate}T00:00:00Z`);
  date.setUTCDate(date.getUTCDate() + days);
  return date.toISOString().slice(0, 10);
}

/**
 * The reference data every order-to-cash page picks from -- customers, items, accounts, tax, contracts,
 * salespeople, warehouses and fiscal periods -- loaded once per page and offered as auto-complete options,
 * so documents store identifiers rather than typed text.
 */
@Injectable()
export class SalesDocumentLookups {
  private readonly customerService = inject(CustomerService);
  private readonly accountService = inject(AccountService);
  private readonly salespersonService = inject(SalespersonService);
  private readonly taxService = inject(TaxService);
  private readonly discountService = inject(DiscountService);
  private readonly itemLookupService = inject(ItemLookupService);
  private readonly fiscalYearService = inject(FiscalYearService);
  private readonly salesOrderService = inject(SalesOrderService);
  private readonly translate = inject(TranslateService);

  private readonly customers = signal<Customer[]>([]);
  private readonly accounts = signal<Account[]>([]);
  private readonly salespeople = signal<Salesperson[]>([]);
  private readonly contracts = signal<CodeLookup[]>([]);
  private readonly warehouses = signal<WarehouseLookup[]>([]);

  readonly taxCodes = signal<TaxCode[]>([]);
  readonly taxGroups = signal<TaxGroup[]>([]);
  readonly itemOptions = signal<PickerOption[]>([]);
  readonly fiscalYears = signal<FiscalYear[]>([]);
  readonly fiscalPeriods = signal<FiscalPeriod[]>([]);
  /** The discount rule sets the document being drafted may use, narrowed to its party and date. */
  readonly discountRuleSets = signal<DiscountRuleSet[]>([]);

  readonly customerOptions = computed<PickerOption[]>(() => this.customers().map((c) => ({ id: c.id, label: `${c.code} -- ${c.name}` })));
  readonly contractOptions = computed<PickerOption[]>(() => this.contracts().map((c) => ({ id: c.id, label: `${c.code} -- ${c.name}` })));
  readonly salespersonOptions = computed<PickerOption[]>(() => this.salespeople().map((s) => ({ id: s.id, label: `${s.code} -- ${s.name}` })));
  readonly warehouseOptions = computed<PickerOption[]>(() => this.warehouses().map((w) => ({ id: w.id, label: `${w.code} -- ${w.name}` })));
  readonly accountOptions = computed<PickerOption[]>(() =>
    this.accounts()
      .filter((a) => a.isPostingAccount)
      .map((a) => ({ id: a.id, label: `${a.code} -- ${a.name}` })),
  );

  constructor() {
    this.customerService.list(false).subscribe((customers) => this.customers.set(customers));
    this.accountService.list(false).subscribe((accounts) => this.accounts.set(accounts));
    this.salespersonService.list(false).subscribe((salespeople) => this.salespeople.set(salespeople));
    this.discountService.listContracts().subscribe((contracts) => this.contracts.set(contracts));
    this.taxService.listCodes().subscribe((codes) => this.taxCodes.set(codes));
    this.taxService.listGroups().subscribe((groups) => this.taxGroups.set(groups));
    this.itemLookupService.list().subscribe((page) => this.itemOptions.set(page.items.map((i) => ({ id: i.id, label: `${i.code} -- ${i.name}` }))));
    this.salesOrderService.listWarehouses().subscribe((warehouses) => this.warehouses.set(warehouses));
    this.fiscalYearService.list().subscribe((years) => this.fiscalYears.set(years));
  }

  ruleSetsFor(customerId: string, contractId: string | null, date: string): Observable<DiscountRuleSet[]> {
    return this.discountService.listRuleSets({ direction: 'Sales', applicableOn: date, customerId, contractId: contractId ?? undefined });
  }

  loadPeriods(fiscalYearId: string | null): void {
    if (fiscalYearId) {
      this.fiscalYearService.listPeriods(fiscalYearId).subscribe((periods) => this.fiscalPeriods.set(periods));
    } else {
      this.fiscalPeriods.set([]);
    }
  }

  accountCode(accountId: string | null): string {
    return accountId ? (this.accounts().find((a) => a.id === accountId)?.code ?? '') : this.translate.instant('salesOrders.lines.defaultAccount');
  }

  taxLabel(taxCodeId: string | null, taxGroupId: string | null): string {
    if (taxCodeId) return this.taxCodes().find((c) => c.id === taxCodeId)?.code ?? '';
    if (taxGroupId) return this.taxGroups().find((g) => g.id === taxGroupId)?.code ?? '';
    return '';
  }
}
