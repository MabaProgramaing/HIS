import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AppShellLayoutComponent, ButtonComponent, PageHeaderComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { Observable } from 'rxjs';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { ClinicalLookupComponent } from '../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../clinical-reference/clinical-reference.service';
import { InsuranceService } from './insurance.service';
import { ClaimBatch, ClaimBatchDetail, ClaimBatchStatus, ClaimLine, UnclaimedShares, categoryKey, money, payerKindKey } from './patient-billing.models';

interface Rejection {
  amount: number;
  reason: ClinicalLookupItem | null;
}

/**
 * Insurance claims: the insurer shares waiting to be claimed per payer, the monthly claim batches made
 * from them, and each batch's life -- submitted as one invoice to the payer, settled with the payer's
 * line-by-line rejections (credited back on that invoice), and paid.
 */
@Component({
  selector: 'his-emr-insurance-claims-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    PageHeaderComponent,
    EmrNavComponent,
    ClinicalLookupComponent,
    SelectModule,
    FormsModule,
    TranslatePipe,
  ],
  styleUrls: ['./service-prices.page.scss'],
  styles: `
    .ic__section-title { margin: 0; padding: 16px 20px; border-bottom: 1px solid var(--gl-color-border); font-size: 15px; }
    .ic__row { cursor: pointer; }
    .ic__row:hover td, .ic__row--on td { background: var(--gl-color-accent-lighter); }
    .ic__inline { display: flex; flex-flow: row wrap; align-items: flex-end; gap: 12px; padding: 14px 20px; border-top: 1px solid var(--gl-color-border); }
    .ic__inline .sp__field { flex: 0 1 180px; }
    .ic__inline .sp__field--grow { flex: 1 1 260px; }
    .ic__detail { gap: 0; padding: 0; overflow: hidden; border-inline-start: 4px solid var(--gl-color-primary); }
    .ic__detail-head { display: flex; flex-flow: row wrap; align-items: center; gap: 12px; padding: 16px 20px; border-bottom: 1px solid var(--gl-color-border); }
    .ic__detail-title { flex: 1 1 260px; min-width: 0; }
    .ic__detail-title h2 { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; margin: 0; font-size: 17px; }
    .ic__buttons { display: flex; flex-flow: row wrap; gap: 8px; }
    .ic__facts { display: grid; grid-template-columns: repeat(auto-fit, minmax(150px, 1fr)); gap: 10px 16px; padding: 14px 20px; }
    .ic__facts span { display: block; color: var(--gl-color-text-muted); font-size: 12px; }
    .ic__facts strong { font-size: 17px; }
    .ic__reject { display: flex; flex-flow: row wrap; gap: 8px; align-items: flex-end; min-width: 300px; }
    .ic__reject input { width: 110px; }
    .ic__reject his-emr-clinical-lookup { flex: 1 1 200px; }
    .ic__st { display: inline-flex; padding: 2px 10px; border-radius: 50px; font-size: 12px; font-weight: 700; white-space: nowrap; }
    .ic__st--Draft { background: var(--gl-color-warning-bg); color: var(--gl-color-warning-fg); }
    .ic__st--Submitted { background: var(--gl-color-info-bg); color: var(--gl-color-info-fg); }
    .ic__st--Settled, .ic__st--Paid { background: var(--gl-color-success-bg); color: var(--gl-color-success-fg); }
    .ic__st--Rejected { background: var(--gl-color-danger-bg, var(--gl-color-warning-bg)); color: var(--gl-color-danger-fg, var(--gl-color-warning-fg)); }
    .ic__notice { margin: 0 20px 14px; }
    .ic__date { white-space: nowrap; }
  `,
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="sp">
        <gl-page-header icon="pi-send" [title]="'emr.nav.insuranceClaims' | translate" [subtitle]="'emr.ins.claimsSubtitle' | translate" />

        <!-- Unclaimed insurer shares -->
        <section class="sp__list pf-card">
          <h2 class="ic__section-title">{{ 'emr.ins.unclaimed' | translate }}</h2>
          @if (unclaimed().length === 0) {
            <div class="sp__empty">
              <i class="pi pi-check-circle" aria-hidden="true"></i>
              <p>{{ 'emr.ins.nothingUnclaimed' | translate }}</p>
            </div>
          } @else {
            <div class="sp__table-wrap">
              <table class="sp__table">
                <thead>
                  <tr>
                    <th scope="col">{{ 'emr.ins.payer' | translate }}</th>
                    <th scope="col" class="sp__num">{{ 'emr.ins.lines' | translate }}</th>
                    <th scope="col" class="sp__num">{{ 'emr.s.amount' | translate }}</th>
                    <th scope="col">{{ 'emr.ins.serviceDates' | translate }}</th>
                    <th scope="col"><span class="sp__muted">{{ 'emr.s.actions' | translate }}</span></th>
                  </tr>
                </thead>
                <tbody>
                  @for (u of unclaimed(); track u.payerId) {
                    <tr>
                      <td>
                        <span class="sp__name">{{ local(u.payer, u.payerAr) }}</span>
                        <span class="sp__muted">{{ payerKindKey(u.payerKind) | translate }}</span>
                      </td>
                      <td class="sp__num">{{ u.chargeCount }}</td>
                      <td class="sp__num" dir="ltr">{{ money(u.amount) }}</td>
                      <td class="ic__date" dir="ltr">{{ u.oldestServiceDate }} → {{ u.newestServiceDate }}</td>
                      <td class="sp__num">
                        <gl-button variant="secondary" (pressed)="startCreate(u)">{{ 'emr.ins.createClaim' | translate }}</gl-button>
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
          @if (creating(); as u) {
            <div class="ic__inline">
              <strong class="sp__field--grow">{{ 'emr.ins.newClaimFor' | translate: { payer: local(u.payer, u.payerAr) } }}</strong>
              <label class="sp__field">
                <span class="sp__label">{{ 'emr.ins.periodFrom' | translate }}</span>
                <input type="date" class="sp__input" [ngModel]="periodFrom()" (ngModelChange)="periodFrom.set($event)" />
              </label>
              <label class="sp__field">
                <span class="sp__label">{{ 'emr.ins.periodTo' | translate }}</span>
                <input type="date" class="sp__input" [min]="periodFrom()" [ngModel]="periodTo()" (ngModelChange)="periodTo.set($event)" />
              </label>
              <gl-button variant="secondary" (pressed)="creating.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
              <gl-button [disabled]="busy() || !periodFrom() || !periodTo()" (pressed)="create(u)">{{ 'emr.ins.createClaim' | translate }}</gl-button>
            </div>
          }
        </section>

        <!-- Selected claim -->
        @if (detail(); as d) {
          <section class="pf-card ic__detail">
            <div class="ic__detail-head">
              <div class="ic__detail-title">
                <h2>
                  <span dir="ltr">{{ d.batch.number }}</span>
                  <span class="ic__st" [class]="'ic__st ic__st--' + stage(d.batch)">{{ 'emr.ins.stage' + stage(d.batch) | translate }}</span>
                </h2>
                <span class="sp__muted">
                  {{ local(d.batch.payer, d.batch.payerAr) }} · <span dir="ltr">{{ d.batch.periodFrom }} → {{ d.batch.periodTo }}</span>
                  @if (d.batch.invoiceNumber) {
                    · {{ 'emr.ins.invoice' | translate }} <span dir="ltr">{{ d.batch.invoiceNumber }}</span>
                  }
                </span>
              </div>
              <div class="ic__buttons">
                @if (d.batch.status === 'Draft') {
                  <gl-button variant="secondary" [disabled]="busy()" (pressed)="discard(d.batch)">{{ 'emr.ins.discard' | translate }}</gl-button>
                  <gl-button [disabled]="busy() || d.lines.length === 0 || !d.hasOpenFiscalPeriod" (pressed)="submit(d.batch)">{{ 'emr.ins.submit' | translate }}</gl-button>
                }
                @if (d.batch.status === 'Submitted' && !settling()) {
                  <gl-button variant="secondary" [disabled]="d.batch.invoiceStatus === 'Draft'" (pressed)="startSettle()">{{ 'emr.ins.recordResponse' | translate }}</gl-button>
                }
                @if (d.batch.status !== 'Draft' && d.batch.balance > 0 && !paying()) {
                  <gl-button [disabled]="d.batch.invoiceStatus === 'Draft'" (pressed)="startPay(d)">{{ 'emr.ins.recordPayment' | translate }}</gl-button>
                }
                <gl-button variant="secondary" (pressed)="close()">{{ 'emr.ins.close' | translate }}</gl-button>
              </div>
            </div>

            <div class="ic__facts">
              <div><span>{{ 'emr.ins.claimed' | translate }}</span><strong dir="ltr">{{ money(d.batch.claimedAmount) }}</strong></div>
              <div><span>{{ 'emr.ins.rejected' | translate }}</span><strong dir="ltr">{{ money(d.batch.rejectedAmount) }}</strong></div>
              <div><span>{{ 'emr.s.paid' | translate }}</span><strong dir="ltr">{{ money(d.batch.amountPaid) }}</strong></div>
              <div><span>{{ 'emr.s.balance' | translate }}</span><strong dir="ltr">{{ money(d.batch.balance) }}</strong></div>
            </div>

            @if (!d.hasOpenFiscalPeriod) {
              <p class="sp__hint ic__notice"><i class="pi pi-info-circle" aria-hidden="true"></i>{{ 'emr.s.noOpenFiscalPeriod' | translate }}</p>
            }
            @if (d.batch.invoiceStatus === 'Draft') {
              <p class="sp__hint ic__notice"><i class="pi pi-info-circle" aria-hidden="true"></i>{{ 'emr.ins.invoiceIsDraft' | translate }}</p>
            }

            @if (paying()) {
              <div class="ic__inline">
                <label class="sp__field">
                  <span class="sp__label">{{ 'emr.s.amount' | translate }} <span class="sp__req">*</span></span>
                  <input type="number" class="sp__input" dir="ltr" min="0.01" step="0.01" [max]="d.batch.balance" [ngModel]="payAmount()" (ngModelChange)="payAmount.set(+$event)" />
                </label>
                <label class="sp__field sp__field--grow" for="ic-cash">
                  <span class="sp__label">{{ 'emr.s.cashAccount' | translate }} <span class="sp__req">*</span></span>
                  <p-select
                    inputId="ic-cash"
                    [options]="d.cashAccounts"
                    optionLabel="name"
                    optionValue="id"
                    [ngModel]="cashAccountId()"
                    (ngModelChange)="cashAccountId.set($event)"
                    [placeholder]="'emr.s.chooseCashAccount' | translate"
                    appendTo="body"
                    fluid
                  />
                </label>
                <label class="sp__field">
                  <span class="sp__label">{{ 'emr.s.paymentReference' | translate }}</span>
                  <input class="sp__input" maxlength="100" dir="ltr" [ngModel]="payReference()" (ngModelChange)="payReference.set($event)" />
                </label>
                <gl-button variant="secondary" (pressed)="paying.set(false)">{{ 'emr.s.cancel' | translate }}</gl-button>
                <gl-button
                  [disabled]="busy() || !cashAccountId() || payAmount() <= 0 || payAmount() > d.batch.balance"
                  (pressed)="pay(d.batch)"
                >
                  {{ 'emr.s.recordPayment' | translate }}
                </gl-button>
              </div>
            }

            @if (settling()) {
              <div class="ic__inline">
                <span class="sp__field--grow sp__muted">{{ 'emr.ins.settleHint' | translate }}</span>
                <strong dir="ltr">{{ 'emr.ins.rejectedTotal' | translate: { amount: money(rejectedTotal()) } }}</strong>
                <gl-button variant="secondary" (pressed)="settling.set(false)">{{ 'emr.s.cancel' | translate }}</gl-button>
                <gl-button [disabled]="busy() || !rejectionsValid()" (pressed)="settle(d)">{{ 'emr.ins.settle' | translate }}</gl-button>
              </div>
            }

            <div class="sp__table-wrap">
              <table class="sp__table">
                <thead>
                  <tr>
                    <th scope="col">{{ 'emr.s.date' | translate }}</th>
                    <th scope="col">{{ 'emr.ins.patient' | translate }}</th>
                    <th scope="col">{{ 'emr.s.service' | translate }}</th>
                    <th scope="col" class="sp__num">{{ 'emr.s.amount' | translate }}</th>
                    <th scope="col" class="sp__num">{{ 'emr.ins.insurerShare' | translate }}</th>
                    <th scope="col">{{ settling() ? ('emr.ins.rejection' | translate) : ('emr.s.status' | translate) }}</th>
                    @if (d.batch.status === 'Draft') {
                      <th scope="col"><span class="sp__muted">{{ 'emr.s.actions' | translate }}</span></th>
                    }
                  </tr>
                </thead>
                <tbody>
                  @for (l of d.lines; track l.chargeId) {
                    <tr>
                      <td class="ic__date" dir="ltr">{{ l.serviceDate }}</td>
                      <td>
                        <span class="sp__name">{{ l.patientName }}</span>
                        <span class="sp__muted" dir="ltr">MRN {{ l.mrn }}@if (l.memberNumber) { · {{ l.memberNumber }} }</span>
                      </td>
                      <td>
                        <span class="sp__name">{{ local(l.description, l.descriptionAr) }}</span>
                        <span class="sp__muted">
                          {{ categoryKey(l.category) | translate }}
                          @if (l.approvalNumber) {
                            · {{ 'emr.ins.approvalTag' | translate: { number: l.approvalNumber } }}
                          }
                        </span>
                      </td>
                      <td class="sp__num" dir="ltr">{{ money(l.amount) }}</td>
                      <td class="sp__num" dir="ltr"><strong>{{ money(l.insurerShare) }}</strong></td>
                      <td>
                        @if (settling()) {
                          <div class="ic__reject">
                            <input
                              type="number"
                              class="sp__input"
                              dir="ltr"
                              min="0"
                              step="0.01"
                              [max]="l.insurerShare"
                              [attr.aria-label]="'emr.ins.rejectedAmount' | translate"
                              [placeholder]="'emr.ins.rejectedAmount' | translate"
                              [ngModel]="rejection(l).amount || null"
                              (ngModelChange)="setRejection(l, { amount: +$event || 0 })"
                            />
                            @if (rejection(l).amount > 0) {
                              <his-emr-clinical-lookup
                                [source]="rejectionSource"
                                [label]="'emr.ins.rejectionReason' | translate"
                                [placeholder]="'emr.s.typeToSearch' | translate"
                                [required]="true"
                                [item]="rejection(l).reason"
                                (itemChange)="setRejection(l, { reason: $event })"
                              />
                            }
                          </div>
                        } @else if (l.rejectedAmount > 0) {
                          <span class="ic__st ic__st--Rejected" dir="auto">{{ 'emr.ins.rejectedAmountTag' | translate: { amount: money(l.rejectedAmount) } }}</span>
                          <span class="sp__muted">{{ l.rejectionReason }}</span>
                        } @else if (d.batch.status === 'Settled') {
                          <span class="ic__st ic__st--Settled">{{ 'emr.ins.claimAccepted' | translate }}</span>
                        }
                      </td>
                      @if (d.batch.status === 'Draft') {
                        <td class="sp__num">
                          <gl-button variant="secondary" [disabled]="busy()" (pressed)="removeLine(d.batch, l)">{{ 'emr.ins.takeOut' | translate }}</gl-button>
                        </td>
                      }
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          </section>
        }

        <!-- Claims -->
        <section class="sp__list pf-card">
          <div class="sp__filters">
            <strong class="sp__search">{{ 'emr.ins.claims' | translate }}</strong>
            <p-select
              class="sp__filter"
              [options]="statusOptions()"
              optionLabel="label"
              optionValue="value"
              [ngModel]="statusFilter()"
              (ngModelChange)="statusFilter.set($event); loadClaims()"
              [ariaLabel]="'emr.s.status' | translate"
              appendTo="body"
            />
          </div>
          @if (claims().length === 0) {
            <div class="sp__empty">
              <i class="pi pi-send" aria-hidden="true"></i>
              <p>{{ 'emr.ins.noClaims' | translate }}</p>
            </div>
          } @else {
            <div class="sp__table-wrap">
              <table class="sp__table">
                <thead>
                  <tr>
                    <th scope="col">{{ 'emr.ins.claimNumber' | translate }}</th>
                    <th scope="col">{{ 'emr.ins.payer' | translate }}</th>
                    <th scope="col">{{ 'emr.ins.period' | translate }}</th>
                    <th scope="col" class="sp__num">{{ 'emr.ins.lines' | translate }}</th>
                    <th scope="col" class="sp__num">{{ 'emr.ins.claimed' | translate }}</th>
                    <th scope="col" class="sp__num">{{ 'emr.ins.rejected' | translate }}</th>
                    <th scope="col" class="sp__num">{{ 'emr.s.balance' | translate }}</th>
                    <th scope="col">{{ 'emr.s.status' | translate }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (c of claims(); track c.id) {
                    <tr class="ic__row" [class.ic__row--on]="detail()?.batch?.id === c.id" tabindex="0" (click)="open(c.id)" (keydown.enter)="open(c.id)">
                      <td class="sp__code" dir="ltr">{{ c.number }}</td>
                      <td>{{ local(c.payer, c.payerAr) }}</td>
                      <td class="ic__date" dir="ltr">{{ c.periodFrom }} → {{ c.periodTo }}</td>
                      <td class="sp__num">{{ c.lineCount }}</td>
                      <td class="sp__num" dir="ltr">{{ money(c.claimedAmount) }}</td>
                      <td class="sp__num" dir="ltr">{{ money(c.rejectedAmount) }}</td>
                      <td class="sp__num" dir="ltr">{{ money(c.balance) }}</td>
                      <td><span class="ic__st" [class]="'ic__st ic__st--' + stage(c)">{{ 'emr.ins.stage' + stage(c) | translate }}</span></td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
        </section>
      </div>
    </gl-app-shell-layout>
  `,
})
export class InsuranceClaimsPage {
  private readonly insuranceService = inject(InsuranceService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly money = money;
  protected readonly categoryKey = categoryKey;
  protected readonly payerKindKey = payerKindKey;
  protected readonly rejectionSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'reason-claim-rejection' };

  protected readonly unclaimed = signal<UnclaimedShares[]>([]);
  protected readonly claims = signal<ClaimBatch[]>([]);
  protected readonly detail = signal<ClaimBatchDetail | null>(null);
  protected readonly statusFilter = signal<ClaimBatchStatus | null>(null);
  protected readonly busy = signal(false);

  protected readonly creating = signal<UnclaimedShares | null>(null);
  protected readonly periodFrom = signal('');
  protected readonly periodTo = signal('');

  protected readonly settling = signal(false);
  protected readonly rejections = signal<Record<string, Rejection>>({});

  protected readonly paying = signal(false);
  protected readonly payAmount = signal(0);
  protected readonly payReference = signal('');
  protected readonly cashAccountId = signal<string | null>(null);

  protected readonly statusOptions = computed(() => {
    this.translate.currentLang();
    return [
      { value: null, label: this.translate.instant('emr.ins.allClaims') },
      ...(['Draft', 'Submitted', 'Settled'] as ClaimBatchStatus[]).map((s) => ({ value: s, label: this.translate.instant('emr.ins.stage' + s) })),
    ];
  });

  protected readonly rejectedTotal = computed(() => Object.values(this.rejections()).reduce((sum, r) => sum + (r.amount || 0), 0));

  protected readonly rejectionsValid = computed(() => {
    const lines = this.detail()?.lines ?? [];
    return Object.entries(this.rejections()).every(([chargeId, r]) => {
      const line = lines.find((l) => l.chargeId === chargeId);
      return r.amount <= 0 || (!!line && r.amount <= line.insurerShare && !!r.reason);
    });
  });

  constructor() {
    this.refresh();
  }

  protected local(en: string, ar: string | null): string {
    return (this.translate.currentLang() === 'ar' && ar) || en;
  }

  /** What the claim's tag says: its own status, or Paid once the payer settled the invoice in full. */
  protected stage(batch: ClaimBatch): string {
    if (batch.status !== 'Draft' && batch.invoiceStatus === 'Paid') {
      return 'Paid';
    }
    return batch.status;
  }

  protected refresh(): void {
    this.insuranceService
      .unclaimed()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: (rows) => this.unclaimed.set(rows), error: () => this.unclaimed.set([]) });
    this.loadClaims();
    const open = this.detail();
    if (open) {
      this.open(open.batch.id);
    }
  }

  protected loadClaims(): void {
    this.insuranceService
      .claims({ status: this.statusFilter() })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: (rows) => this.claims.set(rows), error: () => this.claims.set([]) });
  }

  protected open(id: string): void {
    this.insuranceService
      .claim(id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (detail) => {
          if (this.detail()?.batch.id !== id) {
            this.settling.set(false);
            this.paying.set(false);
          }
          this.detail.set(detail);
        },
        error: () => this.detail.set(null),
      });
  }

  protected close(): void {
    this.detail.set(null);
    this.settling.set(false);
    this.paying.set(false);
  }

  protected startCreate(u: UnclaimedShares): void {
    this.periodFrom.set(u.oldestServiceDate ?? '');
    this.periodTo.set(u.newestServiceDate ?? '');
    this.creating.set(u);
  }

  protected create(u: UnclaimedShares): void {
    this.run(this.insuranceService.createClaim(u.payerId, this.periodFrom(), this.periodTo()), (id) => {
      this.creating.set(null);
      this.open(id as string);
      return 'emr.ins.claimCreated';
    });
  }

  protected removeLine(batch: ClaimBatch, line: ClaimLine): void {
    this.run(this.insuranceService.removeLine(batch.id, line.chargeId), () => 'emr.ins.lineRemoved');
  }

  protected discard(batch: ClaimBatch): void {
    this.run(this.insuranceService.deleteClaim(batch.id), () => {
      this.detail.set(null);
      return 'emr.ins.claimDiscarded';
    });
  }

  protected submit(batch: ClaimBatch): void {
    this.run(this.insuranceService.submit(batch.id, true), () => 'emr.ins.claimSubmitted');
  }

  protected rejection(line: ClaimLine): Rejection {
    return this.rejections()[line.chargeId] ?? { amount: 0, reason: null };
  }

  protected setRejection(line: ClaimLine, patch: Partial<Rejection>): void {
    this.rejections.set({ ...this.rejections(), [line.chargeId]: { ...this.rejection(line), ...patch } });
  }

  protected startSettle(): void {
    this.rejections.set({});
    this.paying.set(false);
    this.settling.set(true);
  }

  protected settle(detail: ClaimBatchDetail): void {
    const rejections = Object.entries(this.rejections())
      .filter(([, r]) => r.amount > 0 && r.reason)
      .map(([chargeId, r]) => ({ chargeId, amount: r.amount, reasonItemId: (r.reason as ClinicalLookupItem).id }));
    this.run(this.insuranceService.settle(detail.batch.id, rejections), () => {
      this.settling.set(false);
      return 'emr.ins.claimSettled';
    });
  }

  protected startPay(detail: ClaimBatchDetail): void {
    this.settling.set(false);
    this.payAmount.set(detail.batch.balance);
    this.payReference.set('');
    if (!detail.cashAccounts.some((a) => a.id === this.cashAccountId())) {
      this.cashAccountId.set(detail.cashAccounts.length === 1 ? detail.cashAccounts[0].id : null);
    }
    this.paying.set(true);
  }

  protected pay(batch: ClaimBatch): void {
    const cashAccountId = this.cashAccountId();
    if (!cashAccountId) {
      return;
    }
    this.run(this.insuranceService.pay(batch.id, this.payAmount(), cashAccountId, this.payReference().trim() || null), () => {
      this.paying.set(false);
      return 'emr.ins.paymentRecorded';
    });
  }

  private run<T>(request: Observable<T>, success: (value: T) => string): void {
    this.busy.set(true);
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (value) => {
        this.busy.set(false);
        this.toastService.success(this.translate.instant(success(value)));
        this.refresh();
      },
      error: (error: { message?: string }) => {
        this.busy.set(false);
        this.toastService.error(error?.message || this.translate.instant('emr.s.actionFailed'));
        this.refresh();
      },
    });
  }
}
