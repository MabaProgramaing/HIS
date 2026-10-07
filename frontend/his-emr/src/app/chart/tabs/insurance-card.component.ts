import { ChangeDetectionStrategy, Component, DestroyRef, EventEmitter, Input, Output, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { localDateKey } from '../../appointments/appointment.models';
import { InsuranceService } from '../../patient-billing/insurance.service';
import { InsurancePayer, PatientInsurance, categoryKey, money, payerKindKey } from '../../patient-billing/patient-billing.models';

/**
 * The patient's health insurance in the Billing tab: who pays, under which plan and member number, the
 * plan's coverage, and how much of this year's ceiling is used. The desk enrols the patient in a plan
 * (replacing any earlier policy) or makes them self-pay.
 */
@Component({
  selector: 'his-emr-insurance-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, FormsModule, SelectModule, ButtonComponent],
  template: `
    <section class="ins" [class.ins--none]="!insurance">
      <header class="ins__head">
        <span class="ins__icon" aria-hidden="true"><i class="pi pi-shield"></i></span>
        <div class="ins__title">
          <h3>{{ 'emr.ins.title' | translate }}</h3>
          @if (insurance; as i) {
            <p>
              <strong>{{ local(i.payer, i.payerAr) }}</strong>
              <span class="ins__tag">{{ payerKindKey(i.payerKind) | translate }}</span>
              @if (!i.inForce) {
                <span class="ins__tag ins__tag--warn">{{ 'emr.ins.notInForce' | translate }}</span>
              }
            </p>
          } @else {
            <p class="ins__muted">{{ 'emr.ins.selfPay' | translate }}</p>
          }
        </div>
        @if (canWrite && !editing()) {
          <div class="ins__actions">
            <gl-button variant="secondary" (pressed)="startEdit()">
              {{ (insurance ? 'emr.ins.change' : 'emr.ins.add') | translate }}
            </gl-button>
            @if (insurance) {
              <gl-button variant="secondary" [disabled]="busy()" (pressed)="end()">{{ 'emr.ins.makeSelfPay' | translate }}</gl-button>
            }
          </div>
        }
      </header>

      @if (insurance && !editing()) {
        <dl class="ins__facts">
          <div><dt>{{ 'emr.ins.plan' | translate }}</dt><dd>{{ local(insurance.plan, insurance.planAr) }} <span class="ins__muted" dir="ltr">{{ insurance.planCode }}</span></dd></div>
          <div><dt>{{ 'emr.ins.memberNumber' | translate }}</dt><dd dir="ltr">{{ insurance.memberNumber }}</dd></div>
          <div>
            <dt>{{ 'emr.ins.validity' | translate }}</dt>
            <dd dir="ltr">{{ insurance.validFrom }} → {{ insurance.validTo ?? ('emr.ins.openEnded' | translate) }}</dd>
          </div>
          <div><dt>{{ 'emr.ins.visitCopay' | translate }}</dt><dd dir="ltr">{{ money(insurance.visitCopay) }}</dd></div>
          <div>
            <dt>{{ 'emr.ins.annualCap' | translate }}</dt>
            <dd>
              @if (insurance.annualCap !== null) {
                <span dir="ltr">{{ money(insurance.usedThisYear) }} / {{ money(insurance.annualCap) }}</span>
                <span class="ins__bar" role="presentation"><span [style.width.%]="capUsed()"></span></span>
              } @else {
                {{ 'emr.ins.noCap' | translate }}
              }
            </dd>
          </div>
        </dl>
        <div class="ins__coverage">
          @for (c of insurance.coverage; track c.category) {
            <span class="ins__chip" [class.ins__chip--off]="c.coveragePercent === 0">
              {{ categoryKey(c.category) | translate }} <strong dir="ltr">{{ c.coveragePercent }}%</strong>
              @if (c.requiresApproval) {
                <i class="pi pi-verified" [attr.title]="'emr.ins.requiresApproval' | translate" [attr.aria-label]="'emr.ins.requiresApproval' | translate"></i>
              }
            </span>
          } @empty {
            <span class="ins__muted">{{ 'emr.ins.noCoverage' | translate }}</span>
          }
        </div>
      }

      @if (editing()) {
        <div class="ins__form">
          <label class="ins__field ins__field--grow" for="ins-plan">
            <span class="ins__label">{{ 'emr.ins.plan' | translate }} <span class="ins__required">*</span></span>
            <p-select
              inputId="ins-plan"
              [options]="planOptions()"
              optionLabel="label"
              optionValue="value"
              optionGroupLabel="label"
              optionGroupChildren="items"
              [group]="true"
              [filter]="true"
              filterBy="label"
              [ngModel]="planId()"
              (ngModelChange)="planId.set($event)"
              [placeholder]="'emr.ins.choosePlan' | translate"
              [emptyMessage]="'emr.ins.noPlans' | translate"
              appendTo="body"
              fluid
            />
          </label>
          <label class="ins__field">
            <span class="ins__label">{{ 'emr.ins.memberNumber' | translate }} <span class="ins__required">*</span></span>
            <input class="ins__input" maxlength="60" dir="ltr" [ngModel]="memberNumber()" (ngModelChange)="memberNumber.set($event)" />
          </label>
          <label class="ins__field">
            <span class="ins__label">{{ 'emr.ins.validFrom' | translate }} <span class="ins__required">*</span></span>
            <input type="date" class="ins__input" [ngModel]="validFrom()" (ngModelChange)="validFrom.set($event)" />
          </label>
          <label class="ins__field">
            <span class="ins__label">{{ 'emr.ins.validTo' | translate }}</span>
            <input type="date" class="ins__input" [min]="validFrom()" [ngModel]="validTo()" (ngModelChange)="validTo.set($event || null)" />
          </label>
          <div class="ins__form-actions">
            <gl-button variant="secondary" (pressed)="editing.set(false)">{{ 'emr.s.cancel' | translate }}</gl-button>
            <gl-button [disabled]="!canSave() || busy()" (pressed)="save()">{{ 'emr.s.save' | translate }}</gl-button>
          </div>
          @if (insurance) {
            <p class="ins__muted ins__hint">{{ 'emr.ins.replaceHint' | translate }}</p>
          }
        </div>
      }
    </section>
  `,
  styles: `
    .ins { display: grid; gap: 12px; padding: 14px 16px; border: 1px solid var(--gl-color-border); border-radius: 12px; background: var(--gl-color-bg); }
    .ins--none { border-style: dashed; }
    .ins__head { display: flex; flex-wrap: wrap; align-items: center; gap: 12px; }
    .ins__icon {
      display: inline-flex; align-items: center; justify-content: center; width: 40px; height: 40px; border-radius: 10px;
      background: var(--gl-color-accent-lighter); color: var(--gl-color-primary);
    }
    .ins__title { flex: 1 1 200px; min-width: 0; }
    .ins__title h3 { margin: 0; font-size: 15px; }
    .ins__title p { display: flex; flex-wrap: wrap; align-items: center; gap: 6px; margin: 2px 0 0; }
    .ins__actions, .ins__form-actions { display: flex; flex-wrap: wrap; gap: 8px; }
    .ins__form-actions { margin-inline-start: auto; }
    .ins__muted { color: var(--gl-color-text-muted); font-size: 13px; }
    .ins__tag {
      display: inline-flex; padding: 1px 8px; border-radius: 50px; font-size: 11px; font-weight: 700;
      background: var(--gl-color-info-bg); color: var(--gl-color-info-fg);
    }
    .ins__tag--warn { background: var(--gl-color-warning-bg); color: var(--gl-color-warning-fg); }
    .ins__facts { display: grid; grid-template-columns: repeat(auto-fit, minmax(170px, 1fr)); gap: 10px 16px; margin: 0; }
    .ins__facts dt { color: var(--gl-color-text-muted); font-size: 12px; }
    .ins__facts dd { margin: 2px 0 0; font-weight: 600; }
    .ins__bar { display: block; height: 6px; margin-top: 6px; border-radius: 6px; background: var(--gl-color-neutral-bg); overflow: hidden; }
    .ins__bar span { display: block; height: 100%; background: var(--gl-color-primary); }
    .ins__coverage { display: flex; flex-wrap: wrap; gap: 6px; }
    .ins__chip {
      display: inline-flex; align-items: center; gap: 6px; padding: 3px 10px; border: 1px solid var(--gl-color-border); border-radius: 50px;
      font-size: 12px;
    }
    .ins__chip--off { color: var(--gl-color-text-muted); }
    .ins__chip .pi { color: var(--gl-color-warning-fg); font-size: 12px; }
    .ins__form { display: flex; flex-wrap: wrap; align-items: flex-end; gap: 12px 16px; }
    .ins__field { display: flex; flex-direction: column; gap: 6px; min-width: 0; }
    .ins__field--grow { flex: 1 1 260px; }
    .ins__label { font-size: 13px; font-weight: 600; }
    .ins__required { color: var(--gl-color-danger); }
    .ins__input { box-sizing: border-box; height: 40px; padding: 0 12px; border-radius: 10px; font: inherit; }
    .ins__hint { flex-basis: 100%; margin: 0; }
  `,
})
export class InsuranceCardComponent {
  @Input({ required: true }) patientId!: string;
  @Input() insurance: PatientInsurance | null = null;
  @Input() canWrite = false;
  @Output() readonly changed = new EventEmitter<void>();

  private readonly insuranceService = inject(InsuranceService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly money = money;
  protected readonly categoryKey = categoryKey;
  protected readonly payerKindKey = payerKindKey;

  protected readonly payers = signal<InsurancePayer[]>([]);
  protected readonly editing = signal(false);
  protected readonly busy = signal(false);
  protected readonly planId = signal<string | null>(null);
  protected readonly memberNumber = signal('');
  protected readonly validFrom = signal(localDateKey(new Date()));
  protected readonly validTo = signal<string | null>(null);

  protected readonly planOptions = computed(() =>
    this.payers()
      .filter((p) => p.plans.length > 0)
      .map((p) => ({
        label: this.local(p.nameEn, p.nameAr),
        items: p.plans.map((plan) => ({ value: plan.id, label: `${this.local(plan.nameEn, plan.nameAr)} · ${plan.code}` })),
      })),
  );

  protected readonly canSave = computed(() => !!this.planId() && this.memberNumber().trim().length > 0 && !!this.validFrom());

  protected capUsed(): number {
    const i = this.insurance;
    return i?.annualCap ? Math.min(100, (i.usedThisYear / i.annualCap) * 100) : 0;
  }

  protected local(en: string, ar: string | null): string {
    return (this.translate.currentLang() === 'ar' && ar) || en;
  }

  protected startEdit(): void {
    this.planId.set(this.insurance?.planId ?? null);
    this.memberNumber.set(this.insurance?.memberNumber ?? '');
    this.validFrom.set(localDateKey(new Date()));
    this.validTo.set(null);
    this.editing.set(true);
    this.insuranceService
      .payers()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: (payers) => this.payers.set(payers), error: () => this.payers.set([]) });
  }

  protected save(): void {
    const planId = this.planId();
    if (!planId) {
      return;
    }
    this.busy.set(true);
    this.insuranceService
      .setPolicy(this.patientId, { planId, memberNumber: this.memberNumber().trim(), validFrom: this.validFrom(), validTo: this.validTo() })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.done('emr.ins.saved'),
        error: (error: { message?: string }) => this.failed(error),
      });
  }

  protected end(): void {
    this.busy.set(true);
    this.insuranceService
      .endPolicy(this.patientId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.done('emr.ins.ended'),
        error: (error: { message?: string }) => this.failed(error),
      });
  }

  private done(message: string): void {
    this.busy.set(false);
    this.editing.set(false);
    this.toastService.success(this.translate.instant(message));
    this.changed.emit();
  }

  private failed(error: { message?: string }): void {
    this.busy.set(false);
    this.toastService.error(error?.message || this.translate.instant('emr.s.actionFailed'));
  }
}
