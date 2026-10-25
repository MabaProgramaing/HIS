import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AppShellLayoutComponent, AuthService, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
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
    AppShellLayoutComponent, BillingNavComponent, DatePipe, DecimalPipe, FormsModule, TranslatePipe,
    ButtonModule, CardModule, CheckboxModule, SelectModule, TableModule, TagModule,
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

        <p-card [header]="'patientCharges.list.title' | translate">
          <div class="pc-page__row">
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
          </div>

          @if (charges().length === 0) {
            <div class="pc-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-receipt" aria-hidden="true"></i></span>
              <p class="billing-empty__title">{{ (loading() ? 'patientCharges.list.loading' : 'patientCharges.list.emptyTitle') | translate }}</p>
              @if (!loading()) {
                <p class="billing-empty__subtitle">{{ 'patientCharges.list.emptyHint' | translate }}</p>
              }
            </div>
          } @else {
            <p-table [value]="charges()" dataKey="id" styleClass="billing-table" [paginator]="charges().length > 25" [rows]="25" [tableStyle]="{ 'min-width': '64rem' }">
              <ng-template #header>
                <tr>
                  <th>{{ 'patientCharges.col.chargedAt' | translate }}</th>
                  <th>{{ 'patientCharges.col.patient' | translate }}</th>
                  <th>{{ 'patientCharges.col.charge' | translate }}</th>
                  <th class="pc-page__amount">{{ 'patientCharges.col.quantity' | translate }}</th>
                  <th class="pc-page__amount">{{ 'patientCharges.col.unitPrice' | translate }}</th>
                  <th class="pc-page__amount">{{ 'patientCharges.col.amount' | translate }}</th>
                  <th>{{ 'patientCharges.col.status' | translate }}</th>
                  <th>{{ 'patientCharges.col.invoice' | translate }}</th>
                  <th>{{ 'patientCharges.col.returns' | translate }}</th>
                  <th></th>
                </tr>
              </ng-template>
              <ng-template #body let-charge>
                <tr>
                  <td>{{ charge.chargedAt | date: 'yyyy-MM-dd HH:mm' }}</td>
                  <td>
                    <div>{{ charge.patientName }}</div>
                    <div class="pc-page__muted">{{ charge.mrn }}</div>
                  </td>
                  <td>
                    <div>{{ charge.description }}</div>
                    <div class="pc-page__muted">{{ charge.code }} · {{ 'patientCharges.category.' + charge.category | translate }}</div>
                  </td>
                  <td class="pc-page__amount">
                    {{ charge.quantity | number: '1.0-3' }}
                    @if (charge.originalQuantity !== charge.quantity) {
                      <div class="pc-page__muted">{{ 'patientCharges.list.ofOriginal' | translate: { quantity: (charge.originalQuantity | number: '1.0-3') } }}</div>
                    }
                  </td>
                  <td class="pc-page__amount">
                    @if (charge.isPriced) {
                      {{ charge.unitPrice | number: '1.2-2' }}
                    } @else {
                      <p-tag severity="warn" [value]="'patientCharges.list.awaitingPrice' | translate" />
                    }
                  </td>
                  <td class="pc-page__amount">{{ charge.isPriced ? (charge.amount | number: '1.2-2') : '' }}</td>
                  <td><p-tag [severity]="severity(charge.status)" [value]="'patientCharges.status.' + charge.status | translate" /></td>
                  <td>{{ charge.invoiceNumber }}</td>
                  <td>
                    @if (charge.creditDueQuantity > 0) {
                      <div class="pc-page__due">{{ 'patientCharges.list.creditDue' | translate: { quantity: (charge.creditDueQuantity | number: '1.0-3') } }}</div>
                    }
                    @if (charge.creditedQuantity > 0) {
                      <div class="pc-page__muted">{{ 'patientCharges.list.credited' | translate: { quantity: (charge.creditedQuantity | number: '1.0-3') } }}</div>
                    }
                  </td>
                  <td>
                    @if (canCredit() && charge.salesInvoiceId && charge.creditDueQuantity > 0) {
                      <p-button
                        [label]="'patientCharges.list.credit' | translate"
                        icon="pi pi-undo"
                        size="small"
                        severity="secondary"
                        [loading]="crediting() === charge.salesInvoiceId"
                        (onClick)="creditReturns(charge.salesInvoiceId)"
                      />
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
