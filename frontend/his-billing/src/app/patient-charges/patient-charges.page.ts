import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AppShellLayoutComponent, AuthService, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { Customer } from '../customers/customer.models';
import { CustomerService } from '../customers/customer.service';
import { FiscalPeriod, FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { PriceList } from '../price-lists/price-list.models';
import { PriceListService } from '../price-lists/price-list.service';
import { TaxCode } from '../tax/tax.models';
import { TaxService } from '../tax/tax.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { PatientCharge, PatientChargeStatus } from './patient-charge.models';
import { PatientChargeService } from './patient-charge.service';

function today(): string {
  const now = new Date();
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
}

@Component({
  selector: 'his-billing-patient-charges-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, BillingNavComponent, DatePipe, DecimalPipe, FormsModule, RouterLink,
    ButtonModule, CardModule, SelectModule, TableModule, TagModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="pc-page">
        <header class="pc-page__header">
          <div>
            <h1>Patient Charges</h1>
            <p class="pc-page__subtitle">
              What patients were given -- today, medications dispensed by the pharmacy -- waiting for a price and an
              invoice (spec &sect;41). Charges carry no price; they are priced from a price list when invoiced. A return
              before invoicing shrinks the charge; after invoicing it shows as credit due on the charge.
            </p>
          </div>
        </header>

        @if (canManage()) {
          <p-card header="Invoicing defaults">
            <div class="pc-page__row pc-page__row--policy">
              <label class="pc-page__field">
                Price list, when invoicing names none
                <p-select
                  [options]="priceLists()"
                  optionLabel="name"
                  optionValue="id"
                  [showClear]="true"
                  placeholder="None -- invoicing must name one"
                  [ngModel]="defaultPriceListId()"
                  (ngModelChange)="defaultPriceListId.set($event)"
                  [ngModelOptions]="{ standalone: true }"
                />
              </label>
              <label class="pc-page__field">
                Tax code, when invoicing names none
                <p-select
                  [options]="taxCodes()"
                  optionLabel="code"
                  optionValue="id"
                  [showClear]="true"
                  placeholder="None -- lines are untaxed"
                  [ngModel]="defaultTaxCodeId()"
                  (ngModelChange)="defaultTaxCodeId.set($event)"
                  [ngModelOptions]="{ standalone: true }"
                />
              </label>
              <p-button label="Save" icon="pi pi-save" (onClick)="savePolicy()" />
            </div>
          </p-card>
        }

        <p-card header="Charges">
          <div class="pc-page__row pc-page__row--filters">
            <label class="pc-page__field">
              Status
              <p-select
                [options]="statusOptions"
                optionLabel="label"
                optionValue="value"
                [ngModel]="status()"
                (ngModelChange)="onStatusChange($event)"
                [ngModelOptions]="{ standalone: true }"
              />
            </label>
            <label class="pc-page__field">
              Encounter id
              <input type="text" [ngModel]="encounterId()" (ngModelChange)="onEncounterChange($event)" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
            </label>
            <label class="pc-page__field">
              Patient id
              <input type="text" [ngModel]="patientId()" (ngModelChange)="onPatientChange($event)" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
            </label>
          </div>

          @if (charges().length === 0) {
            <p class="pc-page__empty">{{ loading() ? 'Loading...' : 'No charges match.' }}</p>
          } @else {
            <p-table [value]="charges()" [tableStyle]="{ 'min-width': '60rem' }">
              <ng-template #header>
                <tr>
                  <th>Charged</th>
                  <th>Item</th>
                  <th>Patient</th>
                  <th>Encounter</th>
                  <th class="pc-page__amount">Original</th>
                  <th class="pc-page__amount">Quantity</th>
                  <th class="pc-page__amount">Credit due</th>
                  <th class="pc-page__amount">Credited</th>
                  <th>Status</th>
                  <th>Invoice</th>
                  <th></th>
                </tr>
              </ng-template>
              <ng-template #body let-charge>
                <tr>
                  <td>{{ charge.chargedAt | date: 'yyyy-MM-dd HH:mm' }}</td>
                  <td>{{ charge.itemCode }} {{ charge.itemName }}</td>
                  <td class="pc-page__id" [title]="charge.patientId">{{ short(charge.patientId) }}</td>
                  <td class="pc-page__id" [title]="charge.encounterId">{{ short(charge.encounterId) }}</td>
                  <td class="pc-page__amount">{{ charge.originalQuantity | number: '1.0-4' }}</td>
                  <td class="pc-page__amount">{{ charge.quantity | number: '1.0-4' }}</td>
                  <td class="pc-page__amount" [class.pc-page__amount--due]="charge.creditDueQuantity > 0">
                    {{ charge.creditDueQuantity > 0 ? (charge.creditDueQuantity | number: '1.0-4') : '' }}
                  </td>
                  <td class="pc-page__amount">{{ charge.creditedQuantity > 0 ? (charge.creditedQuantity | number: '1.0-4') : '' }}</td>
                  <td><p-tag [severity]="severity(charge.status)" [value]="charge.status" /></td>
                  <td>
                    @if (charge.salesInvoiceId) {
                      <a routerLink="/sales-invoices">{{ charge.salesInvoiceNumber }}</a>
                    }
                  </td>
                  <td>
                    @if (canCredit() && charge.salesInvoiceId && charge.creditDueQuantity > 0) {
                      <p-button label="Credit" icon="pi pi-undo" size="small" severity="secondary" [disabled]="!fiscalPeriodId() || !invoiceDate()" (onClick)="creditReturn(charge.salesInvoiceId)" />
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </p-card>

        @if (canInvoice() || canCredit()) {
          <p-card header="Invoice open charges">
            <p class="pc-page__subtitle">
              Bills the open charges of the encounter or patient filtered above on one draft sales invoice. Leave the
              customer empty to bill the patient's own account (created from their record the first time); name a
              customer to bill an insurer or an employer. Leave the price list empty to use the default.
            </p>
            <div class="pc-page__row">
              <label class="pc-page__field">
                Customer
                <p-select
                  [options]="customers()"
                  optionLabel="name"
                  optionValue="id"
                  [filter]="true"
                  filterBy="name,code"
                  [showClear]="true"
                  placeholder="The patient's own account"
                  [ngModel]="invoiceCustomerId()"
                  (ngModelChange)="invoiceCustomerId.set($event)"
                  [ngModelOptions]="{ standalone: true }"
                />
              </label>
              <label class="pc-page__field">
                Price list
                <p-select
                  [options]="priceLists()"
                  optionLabel="name"
                  optionValue="id"
                  [showClear]="true"
                  placeholder="Default price list"
                  [ngModel]="invoicePriceListId()"
                  (ngModelChange)="invoicePriceListId.set($event)"
                  [ngModelOptions]="{ standalone: true }"
                />
              </label>
              <label class="pc-page__field">
                Fiscal year
                <p-select
                  [options]="fiscalYears()"
                  optionLabel="name"
                  optionValue="id"
                  placeholder="Select..."
                  [ngModel]="fiscalYearId()"
                  (ngModelChange)="onFiscalYearChange($event)"
                  [ngModelOptions]="{ standalone: true }"
                />
              </label>
              <label class="pc-page__field">
                Fiscal period
                <p-select
                  [options]="fiscalPeriods()"
                  optionLabel="name"
                  optionValue="id"
                  placeholder="Select..."
                  [ngModel]="fiscalPeriodId()"
                  (ngModelChange)="fiscalPeriodId.set($event)"
                  [ngModelOptions]="{ standalone: true }"
                />
              </label>
              <label class="pc-page__field">
                Invoice date
                <input type="date" [ngModel]="invoiceDate()" (ngModelChange)="invoiceDate.set($event)" [ngModelOptions]="{ standalone: true }" />
              </label>
              <div class="pc-page__action">
                @if (canInvoice()) {
                  <p-button label="Invoice" icon="pi pi-file" [disabled]="!canSubmit()" (onClick)="invoice()" />
                }
              </div>
            </div>
            @if (!hasScope()) {
              <p class="pc-page__hint">Enter an encounter id or a patient id above to say whose charges to invoice.</p>
            }
          </p-card>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './patient-charges.page.scss',
})
export class PatientChargesPage {
  private readonly chargeService = inject(PatientChargeService);
  private readonly priceListService = inject(PriceListService);
  private readonly customerService = inject(CustomerService);
  private readonly taxService = inject(TaxService);
  private readonly fiscalYearService = inject(FiscalYearService);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  protected readonly statusOptions: { label: string; value: PatientChargeStatus | null }[] = [
    { label: 'All', value: null },
    { label: 'Open', value: 'Open' },
    { label: 'Invoiced', value: 'Invoiced' },
    { label: 'Reversed', value: 'Reversed' },
  ];

  protected readonly status = signal<PatientChargeStatus | null>('Open');
  protected readonly encounterId = signal('');
  protected readonly patientId = signal('');
  protected readonly charges = signal<PatientCharge[]>([]);
  protected readonly loading = signal(false);

  protected readonly priceLists = signal<PriceList[]>([]);
  protected readonly customers = signal<Customer[]>([]);
  protected readonly defaultPriceListId = signal<string | null>(null);
  protected readonly defaultTaxCodeId = signal<string | null>(null);
  protected readonly taxCodes = signal<TaxCode[]>([]);

  protected readonly invoiceCustomerId = signal<string | null>(null);
  protected readonly invoicePriceListId = signal<string | null>(null);
  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly fiscalPeriods = signal<FiscalPeriod[]>([]);
  protected readonly fiscalYearId = signal<string | null>(null);
  protected readonly fiscalPeriodId = signal<string | null>(null);
  protected readonly invoiceDate = signal(today());

  protected readonly canManage = computed(() => this.hasPermission('billing:patient-charges:manage'));
  protected readonly canInvoice = computed(() => this.hasPermission('billing:patient-charges:invoice'));
  protected readonly canCredit = computed(() => this.hasPermission('billing:patient-charges:credit'));
  protected readonly hasScope = computed(() => this.encounterId().trim() !== '' || this.patientId().trim() !== '');
  protected readonly canSubmit = computed(() => this.hasScope() && !!this.fiscalPeriodId() && !!this.invoiceDate());

  constructor() {
    this.load();
    this.priceListService.list().subscribe((lists) => this.priceLists.set(lists));
    this.customerService.list().subscribe((customers) => this.customers.set(customers));
    this.taxService.listCodes().subscribe((codes) => this.taxCodes.set(codes));
    this.fiscalYearService.list().subscribe((years) => this.fiscalYears.set(years));
    this.chargeService.getPolicy().subscribe({
      next: (policy) => {
        this.defaultPriceListId.set(policy.defaultPriceListId);
        this.defaultTaxCodeId.set(policy.defaultTaxCodeId);
      },
      error: () => {
        this.defaultPriceListId.set(null);
        this.defaultTaxCodeId.set(null);
      },
    });
  }

  protected short(id: string): string {
    return id.slice(0, 8);
  }

  protected severity(status: PatientChargeStatus): 'success' | 'info' | 'secondary' {
    return status === 'Open' ? 'info' : status === 'Invoiced' ? 'success' : 'secondary';
  }

  protected onStatusChange(value: PatientChargeStatus | null): void {
    this.status.set(value);
    this.load();
  }

  protected onEncounterChange(value: string): void {
    this.encounterId.set(value);
    this.load();
  }

  protected onPatientChange(value: string): void {
    this.patientId.set(value);
    this.load();
  }

  protected onFiscalYearChange(fiscalYearId: string | null): void {
    this.fiscalYearId.set(fiscalYearId);
    this.fiscalPeriodId.set(null);
    this.fiscalPeriods.set([]);

    if (fiscalYearId) {
      this.fiscalYearService.listPeriods(fiscalYearId).subscribe((periods) => this.fiscalPeriods.set(periods));
    }
  }

  protected savePolicy(): void {
    this.chargeService.setPolicy({ defaultPriceListId: this.defaultPriceListId(), defaultTaxCodeId: this.defaultTaxCodeId() }).subscribe({
      next: () => this.toast.success('Invoicing defaults saved.'),
      error: (err) => this.toast.error(err?.error?.detail ?? 'Failed to save the invoicing defaults.'),
    });
  }

  protected creditReturn(salesInvoiceId: string): void {
    const fiscalPeriodId = this.fiscalPeriodId();

    if (!fiscalPeriodId || !this.invoiceDate()) {
      return;
    }

    this.chargeService
      .creditReturns({ salesInvoiceId, fiscalPeriodId, creditDate: this.invoiceDate() }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toast.success('Credit note raised for the returned quantity.');
          this.load();
        },
        error: (err) => this.toast.error(err?.error?.detail ?? 'Failed to credit the returned charges.'),
      });
  }

  protected invoice(): void {
    const fiscalPeriodId = this.fiscalPeriodId();

    if (!fiscalPeriodId || !this.hasScope()) {
      return;
    }

    this.chargeService
      .invoice(
        {
          fiscalPeriodId,
          invoiceDate: this.invoiceDate(),
          customerId: this.invoiceCustomerId(),
          priceListId: this.invoicePriceListId(),
          encounterId: this.encounterId().trim() || null,
          patientId: this.patientId().trim() || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toast.success('Draft sales invoice created from the open charges.');
          this.load();
        },
        error: (err) => this.toast.error(err?.error?.detail ?? 'Failed to invoice the charges.'),
      });
  }

  private load(): void {
    this.loading.set(true);

    this.chargeService
      .list({ patientId: this.patientId().trim() || null, encounterId: this.encounterId().trim() || null, status: this.status() })
      .subscribe({
        next: (charges) => {
          this.charges.set(charges);
          this.loading.set(false);
        },
        error: () => {
          this.charges.set([]);
          this.loading.set(false);
        },
      });
  }

  private hasPermission(code: string): boolean {
    return this.auth.currentUser()?.permissions.includes(code) ?? false;
  }
}
