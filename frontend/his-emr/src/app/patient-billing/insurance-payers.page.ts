import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AppShellLayoutComponent, ButtonComponent, PageHeaderComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { Observable } from 'rxjs';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { InsuranceService } from './insurance.service';
import {
  Coverage,
  InsurancePayer,
  PAYER_KINDS,
  PayerKind,
  PayerPlan,
  COVERAGE_CATEGORIES,
  ServiceCategory,
  categoryKey,
  money,
  payerKindKey,
} from './patient-billing.models';

interface CoverageRow {
  category: ServiceCategory;
  covered: boolean;
  percent: number;
  requiresApproval: boolean;
}

/**
 * Insurance payers -- government insurance, private insurers, UNRWA and NGOs -- and their plans: the
 * coverage % per service category, which categories need the payer's prior approval, the per-visit
 * co-pay and the yearly ceiling. Each payer gets its own billing account, which its claims are invoiced to.
 */
@Component({
  selector: 'his-emr-insurance-payers-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, PageHeaderComponent, EmrNavComponent, SelectModule, FormsModule, TranslatePipe],
  styleUrls: ['./service-prices.page.scss'],
  styles: `
    .ip__payer { gap: 0; padding: 0; overflow: hidden; }
    .ip__payer-head { display: flex; flex-flow: row wrap; align-items: center; gap: 12px; padding: 16px 20px; border-bottom: 1px solid var(--gl-color-border); }
    .ip__payer-name { flex: 1 1 220px; min-width: 0; }
    .ip__payer-name h2 { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; margin: 0; font-size: 16px; }
    .ip__buttons { display: flex; flex-flow: row wrap; gap: 8px; }
    .ip__cov { display: flex; flex-wrap: wrap; gap: 4px; }
    .ip__cov-chip { display: inline-flex; align-items: center; gap: 4px; padding: 1px 8px; border: 1px solid var(--gl-color-border); border-radius: 50px; font-size: 11px; }
    .ip__cov-chip .pi { color: var(--gl-color-warning-fg); font-size: 10px; }
    .ip__grid { width: 100%; border-collapse: collapse; font-size: 14px; }
    .ip__grid th { padding: 8px 10px; color: var(--gl-color-text-muted); font-size: 12px; text-align: start; }
    .ip__grid td { padding: 6px 10px; border-top: 1px solid var(--gl-color-border); }
    .ip__pct { width: 110px; }
    .ip__no-plans { margin: 0; padding: 16px 20px; color: var(--gl-color-text-muted); }
  `,
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="sp">
        <gl-page-header icon="pi-shield" [title]="'emr.nav.insurancePayers' | translate" [subtitle]="'emr.ins.payersSubtitle' | translate">
          @if (!payerForm() && !planForm()) {
            <div gl-page-header-actions>
              <gl-button (pressed)="openPayer(null)">{{ 'emr.ins.addPayer' | translate }}</gl-button>
            </div>
          }
        </gl-page-header>

        @if (payerForm()) {
          <section class="sp__form pf-card">
            <h2 class="sp__title">{{ (editingPayer() ? 'emr.ins.editPayer' : 'emr.ins.addPayer') | translate }}</h2>
            <div class="sp__grid">
              <label class="sp__field">
                <span class="sp__label">{{ 'emr.s.code' | translate }} <span class="sp__req">*</span></span>
                <input class="sp__input" dir="ltr" maxlength="20" [disabled]="!!editingPayer()" [ngModel]="code()" (ngModelChange)="code.set($event)" />
              </label>
              <label class="sp__field">
                <span class="sp__label">{{ 'emr.s.nameEnglish' | translate }} <span class="sp__req">*</span></span>
                <input class="sp__input" dir="ltr" maxlength="200" [ngModel]="nameEn()" (ngModelChange)="nameEn.set($event)" />
              </label>
              <label class="sp__field">
                <span class="sp__label">{{ 'emr.s.nameArabic' | translate }}</span>
                <input class="sp__input" dir="rtl" maxlength="200" [ngModel]="nameAr()" (ngModelChange)="nameAr.set($event)" />
              </label>
              <label class="sp__field" for="ip-kind">
                <span class="sp__label">{{ 'emr.ins.payerKind' | translate }} <span class="sp__req">*</span></span>
                <p-select
                  inputId="ip-kind"
                  [options]="kindOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [ngModel]="kind()"
                  (ngModelChange)="kind.set($event)"
                  appendTo="body"
                  fluid
                />
              </label>
            </div>
            @if (!editingPayer()) {
              <p class="sp__hint"><i class="pi pi-info-circle" aria-hidden="true"></i>{{ 'emr.ins.payerAccountHint' | translate: { code: 'INS-' + (code() || '…').toUpperCase() } }}</p>
            }
            <div class="sp__actions">
              <gl-button variant="secondary" (pressed)="payerForm.set(false)">{{ 'emr.s.cancel' | translate }}</gl-button>
              <gl-button [disabled]="!canSavePayer() || saving()" (pressed)="savePayer()">{{ 'emr.s.save' | translate }}</gl-button>
            </div>
          </section>
        }

        @if (planForm(); as payer) {
          <section class="sp__form pf-card">
            <h2 class="sp__title">
              {{ (editingPlan() ? 'emr.ins.editPlan' : 'emr.ins.addPlan') | translate }} · {{ local(payer.nameEn, payer.nameAr) }}
            </h2>
            <div class="sp__grid">
              <label class="sp__field">
                <span class="sp__label">{{ 'emr.s.code' | translate }} <span class="sp__req">*</span></span>
                <input class="sp__input" dir="ltr" maxlength="30" [disabled]="!!editingPlan()" [ngModel]="code()" (ngModelChange)="code.set($event)" />
              </label>
              <label class="sp__field">
                <span class="sp__label">{{ 'emr.s.nameEnglish' | translate }} <span class="sp__req">*</span></span>
                <input class="sp__input" dir="ltr" maxlength="200" [ngModel]="nameEn()" (ngModelChange)="nameEn.set($event)" />
              </label>
              <label class="sp__field">
                <span class="sp__label">{{ 'emr.s.nameArabic' | translate }}</span>
                <input class="sp__input" dir="rtl" maxlength="200" [ngModel]="nameAr()" (ngModelChange)="nameAr.set($event)" />
              </label>
              <label class="sp__field">
                <span class="sp__label">{{ 'emr.ins.visitCopayIls' | translate }}</span>
                <input type="number" class="sp__input" dir="ltr" min="0" step="0.01" [ngModel]="copay()" (ngModelChange)="copay.set(+$event)" />
              </label>
              <label class="sp__field">
                <span class="sp__label">{{ 'emr.ins.annualCapIls' | translate }}</span>
                <input
                  type="number"
                  class="sp__input"
                  dir="ltr"
                  min="0"
                  step="0.01"
                  [placeholder]="'emr.ins.noCap' | translate"
                  [ngModel]="cap()"
                  (ngModelChange)="cap.set($event === '' || $event === null ? null : +$event)"
                />
              </label>
            </div>

            <table class="ip__grid">
              <thead>
                <tr>
                  <th scope="col">{{ 'emr.s.serviceCategory' | translate }}</th>
                  <th scope="col">{{ 'emr.ins.covered' | translate }}</th>
                  <th scope="col">{{ 'emr.ins.coveragePercent' | translate }}</th>
                  <th scope="col">{{ 'emr.ins.requiresApproval' | translate }}</th>
                </tr>
              </thead>
              <tbody>
                @for (row of coverage(); track row.category; let i = $index) {
                  <tr>
                    <td>{{ categoryKey(row.category) | translate }}</td>
                    <td>
                      <input
                        type="checkbox"
                        [attr.aria-label]="('emr.ins.covered' | translate) + ' ' + (categoryKey(row.category) | translate)"
                        [ngModel]="row.covered"
                        (ngModelChange)="patchRow(i, { covered: $event })"
                      />
                    </td>
                    <td>
                      <input
                        type="number"
                        class="sp__input ip__pct"
                        dir="ltr"
                        min="0"
                        max="100"
                        step="0.01"
                        [disabled]="!row.covered"
                        [attr.aria-label]="('emr.ins.coveragePercent' | translate) + ' ' + (categoryKey(row.category) | translate)"
                        [ngModel]="row.percent"
                        (ngModelChange)="patchRow(i, { percent: +$event })"
                      />
                    </td>
                    <td>
                      <input
                        type="checkbox"
                        [disabled]="!row.covered"
                        [attr.aria-label]="('emr.ins.requiresApproval' | translate) + ' ' + (categoryKey(row.category) | translate)"
                        [ngModel]="row.requiresApproval"
                        (ngModelChange)="patchRow(i, { requiresApproval: $event })"
                      />
                    </td>
                  </tr>
                }
              </tbody>
            </table>
            <p class="sp__hint"><i class="pi pi-info-circle" aria-hidden="true"></i>{{ 'emr.ins.planHint' | translate }}</p>
            <div class="sp__actions">
              <gl-button variant="secondary" (pressed)="planForm.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
              <gl-button [disabled]="!canSavePlan() || saving()" (pressed)="savePlan(payer)">{{ 'emr.s.save' | translate }}</gl-button>
            </div>
          </section>
        }

        <label class="sp__check">
          <input type="checkbox" [ngModel]="includeInactive()" (ngModelChange)="includeInactive.set($event); load()" />
          {{ 'emr.s.showInactive' | translate }}
        </label>

        @if (loading()) {
          <p class="sp__empty">{{ 'emr.s.loading' | translate }}</p>
        } @else if (payers().length === 0) {
          <section class="pf-card sp__empty">
            <i class="pi pi-shield" aria-hidden="true"></i>
            <p>{{ 'emr.ins.noPayers' | translate }}</p>
          </section>
        }

        @for (p of payers(); track p.id) {
          <section class="pf-card ip__payer" [class.sp__row--off]="!p.isActive">
            <div class="ip__payer-head">
              <div class="ip__payer-name">
                <h2>
                  {{ local(p.nameEn, p.nameAr) }}
                  <span class="sp__chip">{{ payerKindKey(p.kind) | translate }}</span>
                  <span class="sp__status" [class.sp__status--on]="p.isActive">{{ (p.isActive ? 'emr.s.active' : 'emr.s.inactive') | translate }}</span>
                </h2>
                <span class="sp__muted" dir="ltr">{{ p.code }} · INS-{{ p.code }}</span>
              </div>
              <div class="ip__buttons">
                <gl-button variant="secondary" (pressed)="openPlan(p, null)">{{ 'emr.ins.addPlan' | translate }}</gl-button>
                <gl-button variant="secondary" (pressed)="openPayer(p)">{{ 'emr.s.edit' | translate }}</gl-button>
                <gl-button variant="secondary" [disabled]="saving()" (pressed)="togglePayer(p)">
                  {{ (p.isActive ? 'emr.s.deactivate' : 'emr.s.activate') | translate }}
                </gl-button>
              </div>
            </div>

            @if (p.plans.length === 0) {
              <p class="ip__no-plans">{{ 'emr.ins.noPlansYet' | translate }}</p>
            } @else {
              <div class="sp__table-wrap">
                <table class="sp__table">
                  <thead>
                    <tr>
                      <th scope="col">{{ 'emr.ins.plan' | translate }}</th>
                      <th scope="col">{{ 'emr.ins.coverage' | translate }}</th>
                      <th scope="col" class="sp__num">{{ 'emr.ins.visitCopay' | translate }}</th>
                      <th scope="col" class="sp__num">{{ 'emr.ins.annualCap' | translate }}</th>
                      <th scope="col">{{ 'emr.s.status' | translate }}</th>
                      <th scope="col"><span class="sp__muted">{{ 'emr.s.actions' | translate }}</span></th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (plan of p.plans; track plan.id) {
                      <tr [class.sp__row--off]="!plan.isActive">
                        <td>
                          <span class="sp__name">{{ local(plan.nameEn, plan.nameAr) }}</span>
                          <span class="sp__muted sp__code" dir="ltr">{{ plan.code }}</span>
                        </td>
                        <td>
                          <span class="ip__cov">
                            @for (c of plan.coverage; track c.category) {
                              <span class="ip__cov-chip">
                                {{ categoryKey(c.category) | translate }} <strong dir="ltr">{{ c.coveragePercent }}%</strong>
                                @if (c.requiresApproval) {
                                  <i class="pi pi-verified" [attr.title]="'emr.ins.requiresApproval' | translate"></i>
                                }
                              </span>
                            } @empty {
                              <span class="sp__muted">{{ 'emr.ins.noCoverage' | translate }}</span>
                            }
                          </span>
                        </td>
                        <td class="sp__num" dir="ltr">{{ money(plan.visitCopay) }}</td>
                        <td class="sp__num" dir="ltr">{{ plan.annualCap === null ? '—' : money(plan.annualCap) }}</td>
                        <td>
                          <span class="sp__status" [class.sp__status--on]="plan.isActive">{{ (plan.isActive ? 'emr.s.active' : 'emr.s.inactive') | translate }}</span>
                        </td>
                        <td class="sp__num">
                          <span class="ip__buttons">
                            <gl-button variant="secondary" (pressed)="openPlan(p, plan)">{{ 'emr.s.edit' | translate }}</gl-button>
                            <gl-button variant="secondary" [disabled]="saving()" (pressed)="togglePlan(plan)">
                              {{ (plan.isActive ? 'emr.s.deactivate' : 'emr.s.activate') | translate }}
                            </gl-button>
                          </span>
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </section>
        }
      </div>
    </gl-app-shell-layout>
  `,
})
export class InsurancePayersPage {
  private readonly insuranceService = inject(InsuranceService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly money = money;
  protected readonly categoryKey = categoryKey;
  protected readonly payerKindKey = payerKindKey;

  protected readonly payers = signal<InsurancePayer[]>([]);
  protected readonly loading = signal(true);
  protected readonly saving = signal(false);
  protected readonly includeInactive = signal(false);

  protected readonly payerForm = signal(false);
  protected readonly editingPayer = signal<InsurancePayer | null>(null);
  protected readonly planForm = signal<InsurancePayer | null>(null);
  protected readonly editingPlan = signal<PayerPlan | null>(null);

  protected readonly code = signal('');
  protected readonly nameEn = signal('');
  protected readonly nameAr = signal('');
  protected readonly kind = signal<PayerKind>('Government');
  protected readonly copay = signal(0);
  protected readonly cap = signal<number | null>(null);
  protected readonly coverage = signal<CoverageRow[]>([]);

  protected readonly kindOptions = computed(() => {
    this.translate.currentLang();
    return PAYER_KINDS.map((k) => ({ value: k, label: this.translate.instant(payerKindKey(k)) }));
  });

  protected readonly canSavePayer = computed(() => this.code().trim().length > 0 && this.nameEn().trim().length > 0);

  protected readonly canSavePlan = computed(
    () =>
      this.code().trim().length > 0 &&
      this.nameEn().trim().length > 0 &&
      this.copay() >= 0 &&
      (this.cap() === null || (this.cap() as number) > 0) &&
      this.coverage().every((r) => !r.covered || (r.percent >= 0 && r.percent <= 100)),
  );

  constructor() {
    this.load();
  }

  protected local(en: string, ar: string | null): string {
    return (this.translate.currentLang() === 'ar' && ar) || en;
  }

  protected load(): void {
    this.insuranceService
      .payers(this.includeInactive())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (payers) => {
          this.payers.set(payers);
          this.loading.set(false);
        },
        error: () => {
          this.payers.set([]);
          this.loading.set(false);
        },
      });
  }

  protected openPayer(payer: InsurancePayer | null): void {
    this.planForm.set(null);
    this.editingPayer.set(payer);
    this.code.set(payer?.code ?? '');
    this.nameEn.set(payer?.nameEn ?? '');
    this.nameAr.set(payer?.nameAr ?? '');
    this.kind.set(payer?.kind ?? 'Government');
    this.payerForm.set(true);
  }

  protected openPlan(payer: InsurancePayer, plan: PayerPlan | null): void {
    this.payerForm.set(false);
    this.editingPlan.set(plan);
    this.code.set(plan?.code ?? '');
    this.nameEn.set(plan?.nameEn ?? '');
    this.nameAr.set(plan?.nameAr ?? '');
    this.copay.set(plan?.visitCopay ?? 0);
    this.cap.set(plan?.annualCap ?? null);
    this.coverage.set(
      COVERAGE_CATEGORIES.map((category) => {
        const row = plan?.coverage.find((c) => c.category === category);
        return { category, covered: !!row, percent: row?.coveragePercent ?? 100, requiresApproval: row?.requiresApproval ?? false };
      }),
    );
    this.planForm.set(payer);
  }

  protected patchRow(index: number, patch: Partial<CoverageRow>): void {
    this.coverage.set(this.coverage().map((row, i) => (i === index ? { ...row, ...patch } : row)));
  }

  protected savePayer(): void {
    const editing = this.editingPayer();
    const body = { nameEn: this.nameEn().trim(), nameAr: this.nameAr().trim() || null, kind: this.kind() };
    const request: Observable<unknown> = editing
      ? this.insuranceService.updatePayer(editing.id, body)
      : this.insuranceService.createPayer({ ...body, code: this.code().trim().toUpperCase() });
    this.run(request, () => this.payerForm.set(false));
  }

  protected savePlan(payer: InsurancePayer): void {
    const editing = this.editingPlan();
    const coverage: Coverage[] = this.coverage()
      .filter((r) => r.covered)
      .map((r) => ({ category: r.category, coveragePercent: r.percent, requiresApproval: r.requiresApproval }));
    const body = { nameEn: this.nameEn().trim(), nameAr: this.nameAr().trim() || null, visitCopay: this.copay(), annualCap: this.cap(), coverage };
    const request: Observable<unknown> = editing
      ? this.insuranceService.updatePlan(editing.id, body)
      : this.insuranceService.createPlan({ ...body, payerId: payer.id, code: this.code().trim().toUpperCase() });
    this.run(request, () => this.planForm.set(null));
  }

  protected togglePayer(payer: InsurancePayer): void {
    this.run(this.insuranceService.setPayerActive(payer.id, !payer.isActive), () => undefined);
  }

  protected togglePlan(plan: PayerPlan): void {
    this.run(this.insuranceService.setPlanActive(plan.id, !plan.isActive), () => undefined);
  }

  private run(request: Observable<unknown>, done: () => void): void {
    this.saving.set(true);
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.saving.set(false);
        done();
        this.toastService.success(this.translate.instant('emr.ins.saved'));
        this.load();
      },
      error: (error: { message?: string }) => {
        this.saving.set(false);
        this.toastService.error(error?.message || this.translate.instant('emr.s.actionFailed'));
      },
    });
  }
}
