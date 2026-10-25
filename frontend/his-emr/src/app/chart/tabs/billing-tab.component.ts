import { ChangeDetectionStrategy, Component, DestroyRef, Input, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { Observable } from 'rxjs';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { localDateKey, localTime } from '../../appointments/appointment.models';
import { PatientBillingService } from '../../patient-billing/patient-billing.service';
import { InsuranceService } from '../../patient-billing/insurance.service';
import { BillableService, PatientBilling, PatientCharge, PatientInvoice, categoryKey, money } from '../../patient-billing/patient-billing.models';
import { InsuranceCardComponent } from './insurance-card.component';

const CASH_ACCOUNT_KEY = 'emr.billing.cashAccount';

/**
 * The patient's account, from the chart: what they have been charged for (a visit's consultation fee is
 * charged when the visit opens; anything else is added here), invoicing those charges, and taking
 * payment at the desk. Invoices and payments are ordinary billing documents -- this tab only gathers
 * the patient's own.
 */
@Component({
  selector: 'his-emr-billing-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    TranslatePipe,
    FormsModule,
    SelectModule,
    ButtonComponent,
    ClinicalLookupComponent,
    SectionCardComponent,
    EmptyStateComponent,
    InsuranceCardComponent,
  ],
  template: `
    <div class="bill">
      @if (loading()) {
        <p class="bill__muted">{{ 'emr.s.loading' | translate }}</p>
      } @else if (failed()) {
        <his-emr-empty [message]="'emr.s.billingLoadFailed' | translate" [actionLabel]="'emr.s.tryAgain' | translate" (action)="load()" />
      } @else if (billing(); as b) {
        <div class="bill__totals">
          <div class="bill__total">
            <span>{{ (insured() ? 'emr.ins.unbilledPatientShare' : 'emr.s.unbilledCharges') | translate }}</span>
            <strong>{{ money(b.pendingAmount) }}</strong>
          </div>
          @if (insured()) {
            <div class="bill__total bill__total--insurer">
              <span>{{ 'emr.ins.unbilledInsurerShare' | translate }}</span>
              <strong>{{ money(b.pendingInsurerAmount) }}</strong>
            </div>
          }
          <div class="bill__total" [class.bill__total--due]="b.outstandingBalance > 0">
            <span>{{ 'emr.s.balanceDue' | translate }}</span>
            <strong>{{ money(b.outstandingBalance) }}</strong>
          </div>
        </div>

        @if (!b.hasOpenFiscalPeriod) {
          <p class="bill__notice"><i class="pi pi-info-circle" aria-hidden="true"></i>{{ 'emr.s.noOpenFiscalPeriod' | translate }}</p>
        }

        <his-emr-insurance-card [patientId]="patientId" [insurance]="b.insurance" [canWrite]="canWrite()" (changed)="load()" />

        @if (approving(); as charge) {
          <div class="bill__panel">
            <p class="bill__panel-title">{{ 'emr.ins.approvalFor' | translate: { item: name(charge) } }}</p>
            <label class="bill__field bill__field--grow">
              <span class="bill__label">{{ 'emr.ins.approvalNumber' | translate }}</span>
              <input class="bill__input" maxlength="60" dir="ltr" [ngModel]="approvalNumber()" (ngModelChange)="approvalNumber.set($event)" />
            </label>
            <div class="bill__panel-actions">
              <gl-button variant="secondary" (pressed)="approving.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
              <gl-button [disabled]="busy()" (pressed)="saveApproval(charge)">{{ 'emr.s.save' | translate }}</gl-button>
            </div>
          </div>
        }

        <!-- Charges -->
        <his-emr-section [heading]="'emr.s.charges' | translate" icon="pi-receipt" [count]="b.charges.length">
          @if (canWrite()) {
            <div section-actions class="bill__actions">
              <gl-button variant="secondary" (pressed)="adding.set(!adding())">{{ 'emr.s.addCharge' | translate }}</gl-button>
              <gl-button [disabled]="selected().size === 0 || busy() || !b.hasOpenFiscalPeriod" (pressed)="invoiceSelected()">
                {{ 'emr.s.invoiceSelected' | translate: { count: selected().size } }}
              </gl-button>
            </div>
          }

          @if (adding()) {
            <div class="bill__panel">
              <label class="bill__field bill__field--grow" for="bill-service">
                <span class="bill__label">{{ 'emr.s.service' | translate }} <span class="bill__required">*</span></span>
                <p-select
                  inputId="bill-service"
                  [options]="serviceOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [filter]="true"
                  filterBy="label"
                  [ngModel]="newServiceId()"
                  (ngModelChange)="newServiceId.set($event)"
                  [placeholder]="'emr.s.chooseService' | translate"
                  appendTo="body"
                  fluid
                />
              </label>
              <label class="bill__field bill__field--qty">
                <span class="bill__label">{{ 'emr.s.quantity' | translate }}</span>
                <input type="number" class="bill__input" min="1" max="1000" [ngModel]="newQuantity()" (ngModelChange)="newQuantity.set(+$event)" />
              </label>
              <div class="bill__panel-actions">
                <gl-button variant="secondary" (pressed)="adding.set(false)">{{ 'emr.s.cancel' | translate }}</gl-button>
                <gl-button [disabled]="!newServiceId() || newQuantity() <= 0 || busy()" (pressed)="addCharge()">{{ 'emr.s.add' | translate }}</gl-button>
              </div>
            </div>
          }

          @if (voiding(); as charge) {
            <div class="bill__panel bill__panel--danger">
              <p class="bill__panel-title">{{ 'emr.s.voidChargeFor' | translate: { item: charge.description } }}</p>
              <his-emr-clinical-lookup
                class="bill__field--grow"
                [source]="voidReasonSource"
                [label]="'emr.s.voidReason' | translate"
                [required]="true"
                [item]="voidReason()"
                (itemChange)="voidReason.set($event)"
              />
              <div class="bill__panel-actions">
                <gl-button variant="secondary" (pressed)="voiding.set(null)">{{ 'emr.s.keepCharge' | translate }}</gl-button>
                <gl-button variant="danger" [disabled]="!voidReason() || busy()" (pressed)="confirmVoid(charge)">{{ 'emr.s.voidCharge' | translate }}</gl-button>
              </div>
            </div>
          }

          @if (b.charges.length === 0) {
            <his-emr-empty [message]="'emr.s.noCharges' | translate" [hint]="'emr.s.noChargesHint' | translate" />
          } @else {
            <div class="bill__table-wrap">
              <table class="bill__table">
                <thead>
                  <tr>
                    <th scope="col"><span class="bill__sr">{{ 'emr.s.select' | translate }}</span></th>
                    <th scope="col">{{ 'emr.s.date' | translate }}</th>
                    <th scope="col">{{ 'emr.s.service' | translate }}</th>
                    <th scope="col" class="bill__num">{{ 'emr.s.quantity' | translate }}</th>
                    <th scope="col" class="bill__num">{{ 'emr.s.amount' | translate }}</th>
                    @if (insured()) {
                      <th scope="col" class="bill__num">{{ 'emr.ins.insurerShare' | translate }}</th>
                      <th scope="col" class="bill__num">{{ 'emr.ins.patientShare' | translate }}</th>
                    }
                    <th scope="col">{{ 'emr.s.status' | translate }}</th>
                    <th scope="col"><span class="bill__sr">{{ 'emr.s.actions' | translate }}</span></th>
                  </tr>
                </thead>
                <tbody>
                  @for (c of b.charges; track c.id) {
                    <tr [class.bill__row--off]="c.status === 'Voided'">
                      <td>
                        @if (c.status === 'Pending' && canWrite()) {
                          <input
                            type="checkbox"
                            [attr.aria-label]="'emr.s.selectCharge' | translate: { item: c.description }"
                            [checked]="selected().has(c.id)"
                            (change)="toggle(c.id)"
                          />
                        }
                      </td>
                      <td class="bill__when" dir="ltr">{{ when(c.chargedAt) }}</td>
                      <td>
                        <span class="bill__item">{{ name(c) }}</span>
                        <span class="bill__tags">
                          <span class="bill__tag">{{ categoryKey(c.category) | translate }}</span>
                          @if (c.encounterId) {
                            <span class="bill__tag bill__tag--visit"><i class="pi pi-briefcase" aria-hidden="true"></i>{{ 'emr.s.visitCharge' | translate }}</span>
                          }
                          @if (c.appointmentId) {
                            <span class="bill__tag bill__tag--visit"><i class="pi pi-calendar" aria-hidden="true"></i>{{ 'emr.s.fromAppointment' | translate }}</span>
                          }
                          @if (c.clinicalOrderId) {
                            <span class="bill__tag bill__tag--visit"><i class="pi pi-list-check" aria-hidden="true"></i>{{ 'emr.s.fromOrder' | translate }}</span>
                          }
                          @if (c.automatic) {
                            <span class="bill__tag">{{ 'emr.s.automatic' | translate }}</span>
                          }
                          @if (c.needsApproval) {
                            <span class="bill__tag bill__tag--warn"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i>{{ 'emr.ins.needsApproval' | translate }}</span>
                          }
                          @if (c.approvalNumber) {
                            <span class="bill__tag bill__tag--visit" dir="auto"><i class="pi pi-verified" aria-hidden="true"></i>{{ 'emr.ins.approvalTag' | translate: { number: c.approvalNumber } }}</span>
                          }
                          @if (c.copayAmount > 0) {
                            <span class="bill__tag">{{ 'emr.ins.copayTag' | translate: { amount: money(c.copayAmount) } }}</span>
                          }
                          @if (!c.isPriced) {
                            <span class="bill__tag bill__tag--warn"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i>{{ 'emr.s.awaitingPrice' | translate }}</span>
                          }
                          @if (c.creditDueQuantity > 0) {
                            <span class="bill__tag bill__tag--warn">{{ 'emr.s.creditDueTag' | translate: { quantity: c.creditDueQuantity } }}</span>
                          }
                        </span>
                      </td>
                      <td class="bill__num">{{ c.quantity }}</td>
                      <td class="bill__num" dir="ltr">{{ money(c.amount) }}</td>
                      @if (insured()) {
                        <td class="bill__num bill__insurer" dir="ltr">{{ c.status === 'Voided' ? '—' : money(c.insurerShare) }}</td>
                        <td class="bill__num bill__strong" dir="ltr">{{ c.status === 'Voided' ? '—' : money(c.patientShare) }}</td>
                      }
                      <td>
                        <span class="bill__status" [class]="'bill__status bill__status--' + c.status">{{ 'emr.s.chargeStatus' + c.status | translate }}</span>
                        @if (c.invoiceNumber) {
                          <span class="bill__muted" dir="ltr">{{ c.invoiceNumber }}</span>
                        }
                        @if (c.voidReason) {
                          <span class="bill__muted">{{ c.voidReason }}</span>
                        }
                        @if (c.claimStatus) {
                          <span class="bill__claim" [class]="'bill__claim bill__claim--' + c.claimStatus">{{ 'emr.ins.claim' + c.claimStatus | translate }}</span>
                        }
                        @if (c.claimRejectionReason) {
                          <span class="bill__muted">{{ c.claimRejectionReason }}</span>
                        }
                      </td>
                      <td class="bill__row-actions">
                        @if (c.status === 'Pending' && canWrite() && (c.needsApproval || c.approvalNumber)) {
                          <button type="button" class="bill__icon-btn" [attr.aria-label]="'emr.ins.approvalNumber' | translate" [attr.title]="'emr.ins.approvalNumber' | translate" (click)="startApproval(c)">
                            <i class="pi pi-verified" aria-hidden="true"></i>
                          </button>
                        }
                        @if (c.status === 'Pending' && canWrite()) {
                          <button type="button" class="bill__icon-btn" [attr.aria-label]="'emr.s.voidCharge' | translate" [attr.title]="'emr.s.voidCharge' | translate" (click)="startVoid(c)">
                            <i class="pi pi-times" aria-hidden="true"></i>
                          </button>
                        }
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
        </his-emr-section>

        <!-- Invoices -->
        <his-emr-section [heading]="'emr.s.invoices' | translate" icon="pi-file" [count]="b.invoices.length">
          @if (paying(); as invoice) {
            <div class="bill__panel">
              <p class="bill__panel-title">{{ 'emr.s.takePaymentFor' | translate: { number: invoice.number } }}</p>
              <label class="bill__field">
                <span class="bill__label">{{ 'emr.s.amount' | translate }} <span class="bill__required">*</span></span>
                <input type="number" class="bill__input" min="0.01" step="0.01" [max]="invoice.balance" [ngModel]="payAmount()" (ngModelChange)="payAmount.set(+$event)" />
              </label>
              <label class="bill__field bill__field--grow" for="bill-cash">
                <span class="bill__label">{{ 'emr.s.cashAccount' | translate }} <span class="bill__required">*</span></span>
                <p-select
                  inputId="bill-cash"
                  [options]="b.cashAccounts"
                  optionLabel="name"
                  optionValue="id"
                  [ngModel]="cashAccountId()"
                  (ngModelChange)="setCashAccount($event)"
                  [placeholder]="'emr.s.chooseCashAccount' | translate"
                  appendTo="body"
                  fluid
                />
              </label>
              <label class="bill__field">
                <span class="bill__label">{{ 'emr.s.paymentReference' | translate }}</span>
                <input class="bill__input" maxlength="100" dir="ltr" [ngModel]="payReference()" (ngModelChange)="payReference.set($event)" />
              </label>
              <div class="bill__panel-actions">
                <gl-button variant="secondary" (pressed)="paying.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
                <gl-button
                  [disabled]="busy() || !cashAccountId() || payAmount() <= 0 || payAmount() > invoice.balance"
                  (pressed)="confirmPay(invoice)"
                >
                  {{ 'emr.s.recordPayment' | translate }}
                </gl-button>
              </div>
              @if (b.cashAccounts.length === 0) {
                <p class="bill__notice">{{ 'emr.s.noCashAccounts' | translate }}</p>
              }
            </div>
          }

          @if (b.invoices.length === 0) {
            <his-emr-empty [message]="'emr.s.noInvoices' | translate" />
          } @else {
            <div class="bill__table-wrap">
              <table class="bill__table">
                <thead>
                  <tr>
                    <th scope="col">{{ 'emr.s.invoiceNumber' | translate }}</th>
                    <th scope="col">{{ 'emr.s.date' | translate }}</th>
                    <th scope="col" class="bill__num">{{ 'emr.s.total' | translate }}</th>
                    <th scope="col" class="bill__num">{{ 'emr.s.paid' | translate }}</th>
                    <th scope="col" class="bill__num">{{ 'emr.s.balance' | translate }}</th>
                    <th scope="col">{{ 'emr.s.status' | translate }}</th>
                    <th scope="col"><span class="bill__sr">{{ 'emr.s.actions' | translate }}</span></th>
                  </tr>
                </thead>
                <tbody>
                  @for (i of b.invoices; track i.id) {
                    <tr>
                      <td class="bill__strong" dir="ltr">{{ i.number }}</td>
                      <td dir="ltr">{{ i.invoiceDate }}</td>
                      <td class="bill__num" dir="ltr">{{ money(i.amount, i.currencyCode) }}</td>
                      <td class="bill__num" dir="ltr">{{ money(i.amountPaid, i.currencyCode) }}</td>
                      <td class="bill__num bill__strong" dir="ltr">{{ money(i.balance, i.currencyCode) }}</td>
                      <td>
                        <span class="bill__status" [class]="'bill__status bill__status--' + i.status">
                          {{ 'emr.s.invoiceStatus' + i.status | translate }}
                        </span>
                      </td>
                      <td class="bill__row-actions">
                        @if (canWrite() && payable(i)) {
                          <gl-button (pressed)="startPay(i)">{{ 'emr.s.takePayment' | translate }}</gl-button>
                        }
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
        </his-emr-section>
      }
    </div>
  `,
  styles: `
    .bill { display: grid; gap: 16px; }
    .bill__muted { color: var(--gl-color-text-muted); font-size: 12px; display: block; }
    .bill__totals { display: grid; grid-template-columns: repeat(auto-fit, minmax(200px, 1fr)); gap: 12px; }
    .bill__total {
      display: grid; gap: 4px; padding: 14px 16px; border: 1px solid var(--gl-color-border); border-radius: 10px;
      background: var(--gl-color-bg);
    }
    .bill__total span { color: var(--gl-color-text-muted); font-size: 13px; }
    .bill__total strong { font-size: 22px; }
    .bill__total--due { border-color: var(--gl-color-warning-border); background: var(--gl-color-warning-bg); }
    .bill__total--due strong { color: var(--gl-color-warning-fg); }
    .bill__total--insurer { border-color: var(--gl-color-info-border); background: var(--gl-color-info-bg); }
    .bill__total--insurer strong { color: var(--gl-color-info-fg); }
    .bill__insurer { color: var(--gl-color-info-fg); }
    .bill__tag--warn { background: var(--gl-color-warning-bg); color: var(--gl-color-warning-fg); }
    .bill__claim {
      display: inline-flex; margin-top: 4px; padding: 1px 8px; border-radius: 50px; font-size: 11px; font-weight: 700;
      background: var(--gl-color-info-bg); color: var(--gl-color-info-fg);
    }
    .bill__claim--Accepted { background: var(--gl-color-success-bg); color: var(--gl-color-success-fg); }
    .bill__claim--Rejected, .bill__claim--PartlyRejected { background: var(--gl-color-danger-bg, var(--gl-color-warning-bg)); color: var(--gl-color-danger-fg, var(--gl-color-warning-fg)); }
    .bill__notice {
      display: flex; align-items: flex-start; gap: 8px; margin: 0; padding: 10px 14px; border-radius: 10px;
      background: var(--gl-color-info-bg); color: var(--gl-color-info-fg); font-size: 13px;
    }
    .bill__actions { display: flex; flex-wrap: wrap; gap: 8px; }
    .bill__panel {
      display: flex; flex-wrap: wrap; align-items: flex-end; gap: 12px 16px; margin-bottom: 12px; padding: 14px 16px;
      border: 1px solid var(--gl-color-border); border-inline-start: 4px solid var(--gl-color-primary); border-radius: 10px;
    }
    .bill__panel--danger { border-inline-start-color: var(--gl-color-danger); }
    .bill__panel-title { flex-basis: 100%; margin: 0; font-weight: 700; }
    .bill__panel-actions { display: flex; gap: 8px; margin-inline-start: auto; }
    .bill__field { display: flex; flex-direction: column; gap: 6px; min-width: 0; }
    .bill__field--grow { flex: 1 1 260px; }
    .bill__field--qty { width: 110px; }
    .bill__label { font-size: 13px; font-weight: 600; }
    .bill__required { color: var(--gl-color-danger); }
    .bill__input { box-sizing: border-box; width: 100%; height: 40px; padding: 0 12px; border-radius: 10px; font: inherit; }
    .bill__table-wrap { overflow-x: auto; }
    .bill__table { width: 100%; border-collapse: collapse; font-size: 14px; }
    .bill__table th {
      padding: 10px 12px; background: var(--gl-color-surface-subtle, var(--gl-color-bg)); color: var(--gl-color-text-muted);
      font-size: 12px; font-weight: 700; text-align: start; white-space: nowrap;
    }
    .bill__table td { padding: 10px 12px; border-top: 1px solid var(--gl-color-border); vertical-align: middle; }
    .bill__num { text-align: end; white-space: nowrap; font-variant-numeric: tabular-nums; }
    .bill__when { white-space: nowrap; color: var(--gl-color-text-muted); font-size: 12px; }
    .bill__strong { font-weight: 700; }
    .bill__row--off td { color: var(--gl-color-text-muted); }
    .bill__row--off .bill__item { text-decoration: line-through; }
    .bill__item { display: block; font-weight: 600; }
    .bill__tags { display: flex; flex-wrap: wrap; gap: 4px; margin-top: 4px; }
    .bill__tag {
      display: inline-flex; align-items: center; gap: 4px; padding: 1px 8px; border-radius: 50px;
      background: var(--gl-color-neutral-bg); color: var(--gl-color-neutral-fg); font-size: 11px; font-weight: 600;
    }
    .bill__tag .pi { font-size: 10px; }
    .bill__tag--visit { background: var(--gl-color-accent-lighter); color: var(--gl-color-primary); }
    .bill__status {
      display: inline-flex; padding: 2px 10px; border: 1px solid var(--gl-color-neutral-border); border-radius: 50px;
      background: var(--gl-color-neutral-bg); color: var(--gl-color-neutral-fg); font-size: 12px; font-weight: 700; white-space: nowrap;
    }
    .bill__status--Pending, .bill__status--Draft { border-color: var(--gl-color-warning-border); background: var(--gl-color-warning-bg); color: var(--gl-color-warning-fg); }
    .bill__status--Invoiced, .bill__status--Posted, .bill__status--PartiallyPaid { border-color: var(--gl-color-info-border); background: var(--gl-color-info-bg); color: var(--gl-color-info-fg); }
    .bill__status--Paid { border-color: var(--gl-color-success-border); background: var(--gl-color-success-bg); color: var(--gl-color-success-fg); }
    .bill__row-actions { text-align: end; white-space: nowrap; }
    .bill__icon-btn {
      display: inline-flex; align-items: center; justify-content: center; width: 32px; height: 32px;
      border: 1px solid var(--gl-color-border); border-radius: 8px; background: var(--gl-color-bg); color: var(--gl-color-text); cursor: pointer;
    }
    .bill__icon-btn:hover { border-color: var(--gl-color-danger-border); color: var(--gl-color-danger-fg); }
    .bill__sr { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); white-space: nowrap; }
  `,
})
export class BillingTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly billingService = inject(PatientBillingService);
  private readonly insuranceService = inject(InsuranceService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly money = money;
  protected readonly categoryKey = categoryKey;
  protected readonly voidReasonSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'reason-charge-void' };

  protected readonly billing = signal<PatientBilling | null>(null);
  protected readonly services = signal<BillableService[]>([]);
  protected readonly loading = signal(true);
  protected readonly failed = signal(false);
  protected readonly busy = signal(false);
  protected readonly selected = signal<Set<string>>(new Set());

  protected readonly adding = signal(false);
  protected readonly newServiceId = signal<string | null>(null);
  protected readonly newQuantity = signal(1);

  protected readonly voiding = signal<PatientCharge | null>(null);
  protected readonly voidReason = signal<ClinicalLookupItem | null>(null);

  protected readonly approving = signal<PatientCharge | null>(null);
  protected readonly approvalNumber = signal('');

  /** Split columns show while the patient is insured or any charge was split under a policy. */
  protected readonly insured = computed(() => {
    const b = this.billing();
    return !!b && (b.insurance !== null || b.charges.some((c) => c.insurerShare > 0 || c.claimStatus !== null));
  });

  protected readonly paying = signal<PatientInvoice | null>(null);
  protected readonly payAmount = signal(0);
  protected readonly payReference = signal('');
  protected readonly cashAccountId = signal<string | null>(readCashAccount());

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('billing:patient-charges:write'));

  protected readonly serviceOptions = computed(() => {
    const arabic = this.translate.currentLang() === 'ar';
    return this.services().map((s) => ({
      value: s.id,
      label: `${(arabic && s.nameAr) || s.nameEn} · ${s.code} · ${money(s.price)}`,
    }));
  });

  ngOnInit(): void {
    this.load();
    if (this.canWrite()) {
      this.billingService
        .services()
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({ next: (services) => this.services.set(services), error: () => this.services.set([]) });
    }
  }

  protected payable(invoice: PatientInvoice): boolean {
    return (invoice.status === 'Posted' || invoice.status === 'PartiallyPaid') && invoice.balance > 0;
  }

  protected name(charge: PatientCharge): string {
    return (this.translate.currentLang() === 'ar' && charge.descriptionAr) || charge.description;
  }

  protected when(instant: string): string {
    return `${localDateKey(new Date(instant))} ${localTime(instant)}`;
  }

  protected load(): void {
    this.loading.set(this.billing() === null);
    this.failed.set(false);
    this.billingService
      .patient(this.patientId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (billing) => {
          this.billing.set(billing);
          this.loading.set(false);
          // Only charges still pending can stay selected.
          const pending = new Set(billing.charges.filter((c) => c.status === 'Pending').map((c) => c.id));
          this.selected.set(new Set([...this.selected()].filter((id) => pending.has(id))));
        },
        error: () => {
          this.loading.set(false);
          this.failed.set(true);
        },
      });
  }

  protected toggle(id: string): void {
    const next = new Set(this.selected());
    if (next.has(id)) {
      next.delete(id);
    } else {
      next.add(id);
    }
    this.selected.set(next);
  }

  protected addCharge(): void {
    const serviceId = this.newServiceId();
    if (!serviceId) {
      return;
    }
    this.run(this.billingService.addCharge(this.patientId, serviceId, this.newQuantity(), null), () => {
      this.adding.set(false);
      this.newServiceId.set(null);
      this.newQuantity.set(1);
      return this.translate.instant('emr.s.chargeAdded');
    });
  }

  protected startVoid(charge: PatientCharge): void {
    this.voidReason.set(null);
    this.voiding.set(charge);
  }

  protected confirmVoid(charge: PatientCharge): void {
    const reason = this.voidReason();
    if (reason) {
      this.run(this.billingService.voidCharge(charge.id, reason.id), () => {
        this.voiding.set(null);
        return this.translate.instant('emr.s.chargeVoided');
      });
    }
  }

  protected invoiceSelected(): void {
    const ids = [...this.selected()];
    this.run(this.billingService.invoice(this.patientId, ids, true), (result) => {
      this.selected.set(new Set());
      const insurer = result.insurerAmount > 0 ? ' ' + this.translate.instant('emr.ins.insurerPart', { amount: money(result.insurerAmount) }) : '';
      if (!result.invoiceId) {
        return this.translate.instant('emr.ins.fullyCovered', { amount: money(result.insurerAmount) });
      }
      return (
        (result.posted
          ? this.translate.instant('emr.s.invoiceCreated', { number: result.number, amount: money(result.amount) })
          : this.translate.instant('emr.s.invoiceDrafted', { number: result.number, reason: result.notPostedReason ?? '' })) + insurer
      );
    });
  }

  protected startApproval(charge: PatientCharge): void {
    this.approvalNumber.set(charge.approvalNumber ?? '');
    this.approving.set(charge);
  }

  protected saveApproval(charge: PatientCharge): void {
    this.run(this.insuranceService.setApproval(charge.id, this.approvalNumber().trim() || null), () => {
      this.approving.set(null);
      return this.translate.instant('emr.ins.approvalSaved');
    });
  }

  protected startPay(invoice: PatientInvoice): void {
    this.payAmount.set(invoice.balance);
    this.payReference.set('');
    const accounts = this.billing()?.cashAccounts ?? [];
    if (!accounts.some((a) => a.id === this.cashAccountId())) {
      this.cashAccountId.set(accounts.length === 1 ? accounts[0].id : null);
    }
    this.paying.set(invoice);
  }

  protected setCashAccount(id: string | null): void {
    this.cashAccountId.set(id);
    try {
      if (id) {
        localStorage.setItem(CASH_ACCOUNT_KEY, id);
      }
    } catch {
      // The desk picks its till again next time.
    }
  }

  protected confirmPay(invoice: PatientInvoice): void {
    const cashAccountId = this.cashAccountId();
    if (!cashAccountId) {
      return;
    }
    this.run(
      this.billingService.pay(this.patientId, invoice.id, this.payAmount(), cashAccountId, this.payReference().trim() || null),
      () => {
        this.paying.set(null);
        return this.translate.instant('emr.s.paymentRecorded', { amount: money(this.payAmount(), invoice.currencyCode) });
      },
    );
  }

  private run<T>(request: Observable<T>, success: (value: T) => string): void {
    this.busy.set(true);
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (value) => {
        this.busy.set(false);
        this.toastService.success(success(value));
        this.load();
      },
      error: (error: { message?: string }) => {
        this.busy.set(false);
        this.toastService.error(error?.message || this.translate.instant('emr.s.actionFailed'));
        this.load();
      },
    });
  }
}

function readCashAccount(): string | null {
  try {
    return localStorage.getItem(CASH_ACCOUNT_KEY);
  } catch {
    return null;
  }
}
