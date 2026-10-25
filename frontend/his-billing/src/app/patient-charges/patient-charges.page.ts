import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import {
  AppShellLayoutComponent,
  AuthService,
  DataTableCellDirective,
  DataTableComponent,
  DataTableFiltersDirective,
  ToastService,
  type DataTableColumn,
  type DataTableRowAction,
} from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { PriceList } from '../price-lists/price-list.models';
import { PriceListService } from '../price-lists/price-list.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { TaxCode } from '../tax/tax.models';
import { TaxService } from '../tax/tax.service';
import { PatientChargeListItem, PatientChargeStatus } from './patient-charge.models';
import { PatientChargeService } from './patient-charge.service';

const STATUSES: PatientChargeStatus[] = ['Pending', 'Invoiced', 'Voided'];
const CATEGORIES = ['Pharmacy', 'Consultation', 'Procedure', 'Laboratory', 'Imaging', 'Nursing', 'Room', 'Other'];

/**
 * Every patient's charges in one worklist: medication the pharmacy dispensed (priced from the patient price list, or
 * waiting for a price), and the returns that are due a credit note. Charges are invoiced from the patient's chart.
 */
@Component({
  selector: 'his-billing-patient-charges-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, BillingNavComponent, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
    DatePipe, DecimalPipe, FormsModule, TranslatePipe,
    ButtonModule, CardModule, CheckboxModule, SelectModule, TagModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="pc-page">
        <header class="pc-page__header">
          <div>
            <h1>{{ 'patientCharges.title' | translate }}</h1>
            <p class="pc-page__subtitle">{{ 'patientCharges.subtitle' | translate }}</p>
          </div>
        </header>

        @if (canManage()) {
          <p-card [header]="'patientCharges.policy.title' | translate">
            <div class="pc-page__row">
              <label class="pc-page__field">
                {{ 'patientCharges.policy.priceList' | translate }}
                <p-select
                  [options]="priceLists()"
                  optionLabel="name"
                  optionValue="id"
                  [showClear]="true"
                  [filter]="true"
                  filterBy="code,name"
                  [placeholder]="'patientCharges.policy.noPriceList' | translate"
                  [(ngModel)]="defaultPriceListId"
                />
              </label>
              <label class="pc-page__field">
                {{ 'patientCharges.policy.taxCode' | translate }}
                <p-select
                  [options]="taxCodes()"
                  optionLabel="name"
                  optionValue="id"
                  [showClear]="true"
                  [filter]="true"
                  filterBy="code,name"
                  [placeholder]="'patientCharges.policy.noTaxCode' | translate"
                  [(ngModel)]="defaultTaxCodeId"
                />
              </label>
              <div>
                <p-button [label]="'patientCharges.policy.save' | translate" icon="pi pi-save" [loading]="savingPolicy()" (onClick)="savePolicy()" />
              </div>
            </div>
          </p-card>
        }

        <gl-data-table
          [items]="charges()"
          [columns]="chargeColumns()"
          [loading]="loading()"
          [lazy]="false"
          [rowKey]="'id'"
          [title]="'patientCharges.list.title' | translate"
          [showFiltersButton]="true"
          [activeFilterSummary]="activeFilterSummary()"
          (clearFilters)="clearFilters()"
          [rowActions]="chargeRowActions()"
        >
          <ng-template glFilters>
            <label class="pc-page__field">
              {{ 'patientCharges.list.status' | translate }}
              <p-select
                [options]="statusOptions()"
                optionLabel="label"
                optionValue="value"
                [showClear]="true"
                [placeholder]="'patientCharges.list.anyStatus' | translate"
                [ngModel]="status()"
                (ngModelChange)="status.set($event); load()"
              />
            </label>
            <label class="pc-page__field">
              {{ 'patientCharges.list.category' | translate }}
              <p-select
                [options]="categoryOptions()"
                optionLabel="label"
                optionValue="value"
                [showClear]="true"
                [placeholder]="'patientCharges.list.anyCategory' | translate"
                [ngModel]="category()"
                (ngModelChange)="category.set($event); load()"
              />
            </label>
            <label class="pc-page__check">
              <p-checkbox [binary]="true" inputId="pc-credit-due" [ngModel]="creditDueOnly()" (ngModelChange)="creditDueOnly.set($event); load()" />
              {{ 'patientCharges.list.creditDueOnly' | translate }}
            </label>
          </ng-template>
          <ng-template glCell="chargedAt" let-charge>{{ charge.chargedAt | date: 'yyyy-MM-dd HH:mm' }}</ng-template>
          <ng-template glCell="patient" let-charge>
            <div>{{ charge.patientName }}</div>
            <div class="pc-page__muted">{{ charge.mrn }}</div>
          </ng-template>
          <ng-template glCell="charge" let-charge>
            <div>{{ charge.description }}</div>
            <div class="pc-page__muted">{{ charge.code }} · {{ 'patientCharges.category.' + charge.category | translate }}</div>
          </ng-template>
          <ng-template glCell="quantity" let-charge>
            {{ charge.quantity | number: '1.0-3' }}
            @if (charge.originalQuantity !== charge.quantity) {
              <div class="pc-page__muted">{{ 'patientCharges.list.ofOriginal' | translate: { quantity: (charge.originalQuantity | number: '1.0-3') } }}</div>
            }
          </ng-template>
          <ng-template glCell="unitPrice" let-charge>
            @if (charge.isPriced) {
              {{ charge.unitPrice | number: '1.2-2' }}
            } @else {
              <p-tag severity="warn" [value]="'patientCharges.list.awaitingPrice' | translate" />
            }
          </ng-template>
          <ng-template glCell="amount" let-charge>{{ charge.isPriced ? (charge.amount | number: '1.2-2') : '' }}</ng-template>
          <ng-template glCell="status" let-charge>
            <p-tag [severity]="severity(charge.status)" [value]="'patientCharges.status.' + charge.status | translate" />
          </ng-template>
          <ng-template glCell="returns" let-charge>
            @if (charge.creditDueQuantity > 0) {
              <div class="pc-page__due">{{ 'patientCharges.list.creditDue' | translate: { quantity: (charge.creditDueQuantity | number: '1.0-3') } }}</div>
            }
            @if (charge.creditedQuantity > 0) {
              <div class="pc-page__muted">{{ 'patientCharges.list.credited' | translate: { quantity: (charge.creditedQuantity | number: '1.0-3') } }}</div>
            }
          </ng-template>
        </gl-data-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './patient-charges.page.scss',
})
export class PatientChargesPage implements OnInit {
  private readonly chargeService = inject(PatientChargeService);
  private readonly priceListService = inject(PriceListService);
  private readonly taxService = inject(TaxService);
  private readonly authService = inject(AuthService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly charges = signal<PatientChargeListItem[]>([]);
  protected readonly loading = signal(false);
  protected readonly status = signal<PatientChargeStatus | null>('Pending');
  protected readonly category = signal<string | null>('Pharmacy');
  protected readonly creditDueOnly = signal(false);
  protected readonly crediting = signal<string | null>(null);

  protected readonly priceLists = signal<PriceList[]>([]);
  protected readonly taxCodes = signal<TaxCode[]>([]);
  protected defaultPriceListId: string | null = null;
  protected defaultTaxCodeId: string | null = null;
  protected readonly savingPolicy = signal(false);

  protected readonly canManage = computed(() => this.hasPermission('billing:services:manage'));
  protected readonly canCredit = computed(() => this.hasPermission('billing:patient-charges:write'));

  protected readonly statusOptions = computed(() =>
    STATUSES.map((value) => ({ value, label: this.translate.instant(`patientCharges.status.${value}`) })),
  );

  protected readonly categoryOptions = computed(() =>
    CATEGORIES.map((value) => ({ value, label: this.translate.instant(`patientCharges.category.${value}`) })),
  );

  protected readonly activeFilterSummary = computed(() => {
    const summary: string[] = [];
    const status = this.status();
    const category = this.category();
    if (status) summary.push(this.translate.instant(`patientCharges.status.${status}`));
    if (category) summary.push(this.translate.instant(`patientCharges.category.${category}`));
    if (this.creditDueOnly()) summary.push(this.translate.instant('patientCharges.list.creditDueOnly'));
    return summary;
  });

  protected readonly chargeColumns = computed<DataTableColumn<PatientChargeListItem>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'chargedAt', header: this.translate.instant('patientCharges.col.chargedAt'), alwaysVisible: true, exportable: false },
      { key: 'patient', header: this.translate.instant('patientCharges.col.patient'), exportable: false },
      { key: 'charge', header: this.translate.instant('patientCharges.col.charge'), exportable: false },
      { key: 'quantity', header: this.translate.instant('patientCharges.col.quantity'), exportable: false },
      { key: 'unitPrice', header: this.translate.instant('patientCharges.col.unitPrice'), exportable: false },
      { key: 'amount', header: this.translate.instant('patientCharges.col.amount'), exportable: false },
      { key: 'status', header: this.translate.instant('patientCharges.col.status'), exportable: false },
      { key: 'invoice', header: this.translate.instant('patientCharges.col.invoice'), cell: (row) => row.invoiceNumber ?? '' },
      { key: 'returns', header: this.translate.instant('patientCharges.col.returns'), exportable: false },
    ];
  });

  protected readonly chargeRowActions = computed<DataTableRowAction<PatientChargeListItem>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-undo',
        label: this.translate.instant('patientCharges.list.credit'),
        visible: (row) => this.canCredit() && !!row.salesInvoiceId && row.creditDueQuantity > 0,
        disabled: (row) => this.crediting() === row.salesInvoiceId,
        onClick: (row) => row.salesInvoiceId && this.creditReturns(row.salesInvoiceId),
      },
    ];
  });

  protected clearFilters(): void {
    this.status.set(null);
    this.category.set(null);
    this.creditDueOnly.set(false);
    this.load();
  }

  ngOnInit(): void {
    this.load();

    if (this.canManage()) {
      this.priceListService.list().subscribe({ next: (lists) => this.priceLists.set(lists) });
      this.taxService.listCodes().subscribe({ next: (codes) => this.taxCodes.set(codes) });
      this.chargeService.getPolicy().subscribe({
        next: (policy) => {
          this.defaultPriceListId = policy.defaultPriceListId;
          this.defaultTaxCodeId = policy.defaultTaxCodeId;
        },
      });
    }
  }

  protected load(): void {
    this.loading.set(true);
    this.chargeService.list({ status: this.status(), category: this.category(), creditDueOnly: this.creditDueOnly() }).subscribe({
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

  protected savePolicy(): void {
    this.savingPolicy.set(true);
    this.chargeService.setPolicy({ defaultPriceListId: this.defaultPriceListId, defaultTaxCodeId: this.defaultTaxCodeId }).subscribe({
      next: () => {
        this.savingPolicy.set(false);
        this.toastService.success(this.translate.instant('patientCharges.toast.policySaved'));
      },
      error: () => this.savingPolicy.set(false),
    });
  }

  protected creditReturns(salesInvoiceId: string): void {
    this.crediting.set(salesInvoiceId);
    this.chargeService.creditReturns(salesInvoiceId, crypto.randomUUID()).subscribe({
      next: () => {
        this.crediting.set(null);
        this.toastService.success(this.translate.instant('patientCharges.toast.credited'));
        this.load();
      },
      error: () => this.crediting.set(null),
    });
  }

  protected severity(status: PatientChargeStatus): 'info' | 'success' | 'secondary' {
    return status === 'Pending' ? 'info' : status === 'Invoiced' ? 'success' : 'secondary';
  }

  private hasPermission(code: string): boolean {
    return this.authService.currentUser()?.permissions.includes(code) ?? false;
  }
}
