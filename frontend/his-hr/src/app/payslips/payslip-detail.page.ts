import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { LeaveType } from '../leave-config/leave-config.models';
import { LeaveTypeService } from '../leave-config/leave-config.service';
import { PayrollComponent } from '../payroll-components/payroll-components.models';
import { PayrollComponentService } from '../payroll-components/payroll-components.service';
import { PAYSLIP_LINE_COMPONENT_TYPES, PAYSLIP_STATUSES, Payslip, PayslipLine } from './payslips.models';
import { PayslipService } from './payslips.service';

const VOIDABLE_STATUSES = ['Calculated', 'Locked'];
const LEAVE_ENCASHMENT_SOURCE_EVENT_TYPE = 'LeaveEncashment';

@Component({
  selector: 'his-hr-payslip-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, FormsModule, SelectModule, TableModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (payslip(); as p) {
        <div class="contract-form">
          <h1>{{ p.employeeName }}</h1>

          <div class="contract-form__status-bar">
            <span>
              {{ 'common.status' | translate }}:
              <span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(p.status)">{{ statusLabels()[p.status] ?? p.status }}</span> &middot;
              {{ 'payslips.detail.netPay' | translate }}: {{ p.netPay }}
            </span>
            <div class="contract-form__status-actions">
              @if (isVoidable(p.status)) {
                <gl-button variant="danger" [loading]="voidLoading()" [disabled]="!voidReasonInput" (pressed)="voidPayslip()">{{ 'payslips.detail.void' | translate }}</gl-button>
              }
            </div>
          </div>

          @if (isVoidable(p.status)) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'payslips.detail.voidReasonSection' | translate }}</div>
              <gl-input [label]="'payslips.detail.reason' | translate" [required]="true" [(ngModel)]="voidReasonInput" [ngModelOptions]="{ standalone: true }" />
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'payslips.detail.summary' | translate }}</div>
            <p>{{ 'common.currency' | translate }}: {{ p.currency ?? '—' }}</p>
            <p>{{ 'payslips.detail.baseSalary' | translate }}: {{ p.baseSalarySnapshot }}</p>
            <p>{{ 'payslips.detail.grossEarnings' | translate }}: {{ p.grossEarnings }}</p>
            <p>{{ 'payslips.detail.totalDeductions' | translate }}: {{ p.totalDeductions }}</p>
            <p>{{ 'payslips.detail.employerContributions' | translate }}: {{ p.totalEmployerContributions }}</p>
            <p>{{ 'payslips.detail.netPay' | translate }}: {{ p.netPay }}</p>
            <p>
              {{ 'payslips.detail.ytdGross' | translate }}: {{ p.ytdGrossEarnings }} &middot;
              {{ 'payslips.detail.ytdDeductions' | translate }}: {{ p.ytdTotalDeductions }} &middot;
              {{ 'payslips.detail.ytdNet' | translate }}: {{ p.ytdNetPay }}
            </p>
            @if (p.voidReason) { <p>{{ 'payslips.detail.voidReasonPrefix' | translate }}: {{ p.voidReason }}</p> }
            @if (p.reverseReason) { <p>{{ 'payslips.detail.reversalReasonPrefix' | translate }}: {{ p.reverseReason }}</p> }
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'payslips.detail.linesSection' | translate }}</div>
            <p-table [value]="lines()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>{{ 'payslips.detail.component' | translate }}</th>
                  <th>{{ 'common.type' | translate }}</th>
                  <th>{{ 'payslips.detail.amount' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-l>
                <tr>
                  <td>{{ l.componentCodeSnapshot }} — {{ l.componentNameSnapshot }}</td>
                  <td>{{ componentTypeLabels()[l.componentType] ?? l.componentType }}</td>
                  <td>{{ l.amount }}</td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="3" class="privilege-detail__empty">{{ 'payslips.detail.noLines' | translate }}</td></tr>
              </ng-template>
            </p-table>
          </section>

          @if (p.status === 'Calculated') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'payslips.detail.addManualLine' | translate }}</div>
              <div class="contract-form__row">
                <label class="contract-form__field" for="payslip-line-component">
                  {{ 'payslips.detail.component' | translate }} <span aria-hidden="true">*</span>
                  <p-select
                    inputId="payslip-line-component"
                    [(ngModel)]="lineComponentIdInput"
                    [ngModelOptions]="{ standalone: true }"
                    [options]="componentOptions()"
                    optionLabel="label"
                    optionValue="value"
                    [placeholder]="'payslips.detail.selectComponent' | translate"
                    [filter]="true"
                    fluid
                  />
                </label>
                <gl-input [label]="'payslips.detail.amount' | translate" type="number" [required]="true" [(ngModel)]="lineAmountInput" [ngModelOptions]="{ standalone: true }" />
              </div>

              @if (isLeaveEncashmentSelected()) {
                <div class="contract-form__row">
                  <label class="contract-form__field" for="payslip-line-leave-type">
                    {{ 'payslips.detail.leaveType' | translate }} <span aria-hidden="true">*</span>
                    <p-select
                      inputId="payslip-line-leave-type"
                      [(ngModel)]="lineLeaveTypeIdInput"
                      [ngModelOptions]="{ standalone: true }"
                      [options]="leaveTypes()"
                      optionLabel="name"
                      optionValue="id"
                      [placeholder]="'payslips.detail.selectLeaveType' | translate"
                      fluid
                    />
                  </label>
                  <gl-input [label]="'payslips.detail.encashedDays' | translate" type="number" [(ngModel)]="lineEncashedDaysInput" [ngModelOptions]="{ standalone: true }" />
                </div>
              }

              <div class="master-data-page__form-actions">
                <gl-button [loading]="addingLine()" [disabled]="!lineComponentIdInput || !lineAmountInput" (pressed)="addLine()">{{ 'payslips.detail.addLine' | translate }}</gl-button>
              </div>
            </section>
          }
        </div>
      } @else {
        <div class="contract-form">
          <div class="contract-form__card">
            <gl-skeleton height="1.75rem" width="14rem" />
            <gl-skeleton height="1rem" width="20rem" />
          </div>
          <div class="contract-form__card">
            <gl-skeleton height="1.25rem" width="10rem" />
            <gl-skeleton height="1rem" />
            <gl-skeleton height="1rem" />
            <gl-skeleton height="1rem" width="60%" />
          </div>
        </div>
      }
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privilege-request-detail.page.scss',
})
export class PayslipDetailPage {
  private readonly payslipService = inject(PayslipService);
  private readonly componentService = inject(PayrollComponentService);
  private readonly leaveTypeService = inject(LeaveTypeService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly translate = inject(TranslateService);

  protected readonly payslip = signal<Payslip | null>(null);
  protected readonly lines = signal<PayslipLine[]>([]);
  protected readonly components = signal<PayrollComponent[]>([]);
  protected readonly componentOptions = computed(() => this.components().map((c) => ({ label: `${c.code} — ${c.name}`, value: c.id })));
  protected readonly leaveTypes = signal<LeaveType[]>([]);
  protected readonly voidLoading = signal(false);
  protected readonly addingLine = signal(false);

  protected readonly badgeTone = statusBadgeTone;

  protected readonly statusLabels = computed(() => {
    this.translate.currentLang();
    return Object.fromEntries(PAYSLIP_STATUSES.map((s) => [s.name, this.translate.instant(`payslips.statuses.${s.translationKey}`)])) as Partial<Record<string, string>>;
  });

  protected readonly componentTypeLabels = computed(() => {
    this.translate.currentLang();
    return Object.fromEntries(
      PAYSLIP_LINE_COMPONENT_TYPES.map((t) => [t.name, this.translate.instant(`payslips.lineItems.componentTypes.${t.translationKey}`)]),
    ) as Partial<Record<string, string>>;
  });

  protected voidReasonInput = '';
  protected lineComponentIdInput: string | null = null;
  protected lineAmountInput = 0;
  protected lineLeaveTypeIdInput: string | null = null;
  protected lineEncashedDaysInput: number | null = null;

  private payslipId!: string;

  constructor() {
    this.componentService.list(null, false).subscribe((components) => this.components.set([...components]));
    this.leaveTypeService.list(false).subscribe((types) => this.leaveTypes.set([...types]));

    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.payslipId = id;
        this.load();
      }
    });
  }

  protected isVoidable(status: string): boolean {
    return VOIDABLE_STATUSES.includes(status);
  }

  protected isLeaveEncashmentSelected(): boolean {
    const component = this.components().find((c) => c.id === this.lineComponentIdInput);
    return component?.sourceEventType === LEAVE_ENCASHMENT_SOURCE_EVENT_TYPE;
  }

  private load(): void {
    this.voidReasonInput = '';
    this.resetLineForm();
    this.payslipService.getById(this.payslipId).subscribe((payslip) => this.payslip.set(payslip));
    this.loadLines();
  }

  private loadLines(): void {
    this.payslipService.listLines(this.payslipId).subscribe((lines) => this.lines.set([...lines]));
  }

  private resetLineForm(): void {
    this.lineComponentIdInput = null;
    this.lineAmountInput = 0;
    this.lineLeaveTypeIdInput = null;
    this.lineEncashedDaysInput = null;
  }

  protected voidPayslip(): void {
    if (!this.voidReasonInput) {
      return;
    }

    this.voidLoading.set(true);

    this.payslipService.voidPayslip(this.payslipId, this.voidReasonInput).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('payslips.toast.voided'));
        this.voidLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('payslips.toast.voidFailed'));
        this.voidLoading.set(false);
      },
    });
  }

  protected addLine(): void {
    if (!this.lineComponentIdInput || !this.lineAmountInput) {
      return;
    }

    this.addingLine.set(true);

    this.payslipService
      .addLine(
        this.payslipId,
        {
          payrollComponentId: this.lineComponentIdInput,
          amount: this.lineAmountInput,
          leaveTypeId: this.isLeaveEncashmentSelected() ? this.lineLeaveTypeIdInput : null,
          encashedDays: this.isLeaveEncashmentSelected() ? this.lineEncashedDaysInput : null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('payslips.toast.lineAdded'));
          this.addingLine.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('payslips.toast.lineAddFailed'));
          this.addingLine.set(false);
        },
      });
  }
}
