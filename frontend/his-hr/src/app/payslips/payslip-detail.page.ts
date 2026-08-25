import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { LeaveType } from '../leave-config/leave-config.models';
import { LeaveTypeService } from '../leave-config/leave-config.service';
import { PayrollComponent } from '../payroll-components/payroll-components.models';
import { PayrollComponentService } from '../payroll-components/payroll-components.service';
import { Payslip, PayslipLine } from './payslips.models';
import { PayslipService } from './payslips.service';

const VOIDABLE_STATUSES = ['Calculated', 'Locked'];
const LEAVE_ENCASHMENT_SOURCE_EVENT_TYPE = 'LeaveEncashment';

@Component({
  selector: 'his-hr-payslip-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, SelectModule, TableModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (payslip(); as p) {
        <div class="contract-form">
          <h1>{{ p.employeeName }}</h1>

          <div class="contract-form__status-bar">
            <span>Status: <strong>{{ p.status }}</strong> &middot; Net Pay: {{ p.netPay }}</span>
            <div class="contract-form__status-actions">
              @if (isVoidable(p.status)) {
                <gl-button variant="danger" [loading]="voidLoading()" [disabled]="!voidReasonInput" (pressed)="voidPayslip()">Void</gl-button>
              }
            </div>
          </div>

          @if (isVoidable(p.status)) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Void Reason</div>
              <gl-input label="Reason" [required]="true" [(ngModel)]="voidReasonInput" [ngModelOptions]="{ standalone: true }" />
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">Summary</div>
            <p>Base Salary: {{ p.baseSalarySnapshot }}</p>
            <p>Gross Earnings: {{ p.grossEarnings }}</p>
            <p>Total Deductions: {{ p.totalDeductions }}</p>
            <p>Employer Contributions: {{ p.totalEmployerContributions }}</p>
            <p>Net Pay: {{ p.netPay }}</p>
            <p>YTD Gross: {{ p.ytdGrossEarnings }} &middot; YTD Deductions: {{ p.ytdTotalDeductions }} &middot; YTD Net: {{ p.ytdNetPay }}</p>
            @if (p.voidReason) { <p>Void reason: {{ p.voidReason }}</p> }
            @if (p.reverseReason) { <p>Reversal reason: {{ p.reverseReason }}</p> }
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">Lines</div>
            <p-table [value]="lines()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>Component</th>
                  <th>Type</th>
                  <th>Amount</th>
                </tr>
              </ng-template>
              <ng-template #body let-l>
                <tr>
                  <td>{{ l.componentCodeSnapshot }} — {{ l.componentNameSnapshot }}</td>
                  <td>{{ l.componentType }}</td>
                  <td>{{ l.amount }}</td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="3" class="privilege-detail__empty">No lines yet.</td></tr>
              </ng-template>
            </p-table>
          </section>

          @if (p.status === 'Calculated') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Add Manual Line</div>
              <div class="contract-form__row">
                <label class="contract-form__field" for="payslip-line-component">
                  Component <span aria-hidden="true">*</span>
                  <p-select
                    inputId="payslip-line-component"
                    [(ngModel)]="lineComponentIdInput"
                    [ngModelOptions]="{ standalone: true }"
                    [options]="componentOptions()"
                    optionLabel="label"
                    optionValue="value"
                    placeholder="Select component..."
                    [filter]="true"
                    fluid
                  />
                </label>
                <gl-input label="Amount" type="number" [required]="true" [(ngModel)]="lineAmountInput" [ngModelOptions]="{ standalone: true }" />
              </div>

              @if (isLeaveEncashmentSelected()) {
                <div class="contract-form__row">
                  <label class="contract-form__field" for="payslip-line-leave-type">
                    Leave Type <span aria-hidden="true">*</span>
                    <p-select
                      inputId="payslip-line-leave-type"
                      [(ngModel)]="lineLeaveTypeIdInput"
                      [ngModelOptions]="{ standalone: true }"
                      [options]="leaveTypes()"
                      optionLabel="name"
                      optionValue="id"
                      placeholder="Select leave type..."
                      fluid
                    />
                  </label>
                  <gl-input label="Encashed Days" type="number" [(ngModel)]="lineEncashedDaysInput" [ngModelOptions]="{ standalone: true }" />
                </div>
              }

              <div class="master-data-page__form-actions">
                <gl-button [loading]="addingLine()" [disabled]="!lineComponentIdInput || !lineAmountInput" (pressed)="addLine()">Add Line</gl-button>
              </div>
            </section>
          }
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

  protected readonly payslip = signal<Payslip | null>(null);
  protected readonly lines = signal<PayslipLine[]>([]);
  protected readonly components = signal<PayrollComponent[]>([]);
  protected readonly componentOptions = computed(() => this.components().map((c) => ({ label: `${c.code} — ${c.name}`, value: c.id })));
  protected readonly leaveTypes = signal<LeaveType[]>([]);
  protected readonly voidLoading = signal(false);
  protected readonly addingLine = signal(false);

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
        this.toastService.success('Payslip voided.');
        this.voidLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('This payslip can no longer be voided.');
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
          this.toastService.success('Line added.');
          this.addingLine.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to add line. The payslip may no longer be editable.');
          this.addingLine.set(false);
        },
      });
  }
}
