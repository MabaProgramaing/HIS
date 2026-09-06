import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { CostCenter } from '../cost-centers/cost-center.models';
import { CostCenterService } from '../cost-centers/cost-center.service';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { EXPENSE_CLAIM_STATUSES, EXPENSE_REIMBURSEMENT_STATUSES, ExpenseClaim } from './expense-claims.models';
import { ExpenseClaimService } from './expense-claims.service';

@Component({
  selector: 'his-hr-expense-claims-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, TableModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'expenseClaims.list.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'expenseClaims.list.newSectionTitle' | translate }}</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="claim-employee">
                {{ 'expenseClaims.list.employee' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="claim-employee"
                  formControlName="employeeId"
                  [options]="employeeOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'expenseClaims.list.selectEmployeePlaceholder' | translate"
                  [filter]="true"
                  fluid
                />
              </label>

              <gl-input [label]="'expenseClaims.list.claimNumber' | translate" formControlName="claimNumber" [required]="true" />
              <gl-input [label]="'expenseClaims.list.currency' | translate" formControlName="currency" [required]="true" placeholder="e.g. USD" />

              <label class="master-data-page__field" for="claim-cost-center">
                {{ 'expenseClaims.list.costCenterOptional' | translate }}
                <p-select
                  inputId="claim-cost-center"
                  formControlName="costCenterId"
                  [options]="costCenters()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'expenseClaims.list.none' | translate"
                  [showClear]="true"
                  fluid
                />
              </label>

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">{{ 'expenseClaims.list.createClaim' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'expenseClaims.list.listSectionTitle' | translate }}</h2>

            <p-table [value]="claims()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>{{ 'expenseClaims.list.claimNumber' | translate }}</th>
                  <th>{{ 'expenseClaims.list.employee' | translate }}</th>
                  <th>{{ 'expenseClaims.list.total' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
                  <th>{{ 'expenseClaims.list.reimbursement' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-c>
                <tr (click)="open(c)" class="master-data-page__row">
                  <td class="master-data-page__code">{{ c.claimNumber }}</td>
                  <td>{{ c.employeeName }}</td>
                  <td>{{ c.totalAmount }} {{ c.currency }}</td>
                  <td><span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(c.status)">{{ statusLabels()[c.status] ?? c.status }}</span></td>
                  <td><span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(c.reimbursementStatus)">{{ reimbursementStatusLabels()[c.reimbursementStatus] ?? c.reimbursementStatus }}</span></td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="5" class="master-data-page__empty">{{ 'expenseClaims.list.noResults' | translate }}</td></tr>
              </ng-template>
            </p-table>
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class ExpenseClaimsPage {
  private readonly claimService = inject(ExpenseClaimService);
  private readonly employeeService = inject(EmployeeService);
  private readonly costCenterService = inject(CostCenterService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly translate = inject(TranslateService);

  protected readonly badgeTone = statusBadgeTone;
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((e) => ({ label: `${e.employeeNumber} — ${e.fullName}`, value: e.id })));
  protected readonly costCenters = signal<CostCenter[]>([]);
  protected readonly claims = signal<ExpenseClaim[]>([]);
  protected readonly creating = signal(false);

  protected readonly statusLabels = computed(() => {
    this.translate.currentLang();
    return Object.fromEntries(EXPENSE_CLAIM_STATUSES.map((s) => [s.name, this.translate.instant(`expenseClaims.statuses.${s.translationKey}`)]));
  });
  protected readonly reimbursementStatusLabels = computed(() => {
    this.translate.currentLang();
    return Object.fromEntries(
      EXPENSE_REIMBURSEMENT_STATUSES.map((s) => [s.name, this.translate.instant(`expenseClaims.reimbursementStatuses.${s.translationKey}`)]),
    );
  });

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    claimNumber: [`CLAIM-${Date.now()}`, Validators.required],
    currency: ['USD', [Validators.required, Validators.minLength(3), Validators.maxLength(3)]],
    costCenterId: [null as string | null],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.costCenterService.list(null, null, false, 1, 200).subscribe((page) => this.costCenters.set([...page.items]));
    this.loadClaims();
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.employeeId) {
      return;
    }

    this.creating.set(true);

    this.claimService.create({ ...value, employeeId: value.employeeId }, crypto.randomUUID()).subscribe({
      next: (id) => {
        this.toastService.success(this.translate.instant('expenseClaims.toast.created'));
        this.creating.set(false);
        this.router.navigate(['/expense-claims', id]);
      },
      error: () => {
        this.toastService.error(this.translate.instant('expenseClaims.toast.createFailed'));
        this.creating.set(false);
      },
    });
  }

  protected open(claim: ExpenseClaim): void {
    this.router.navigate(['/expense-claims', claim.id]);
  }

  private loadClaims(): void {
    this.claimService.list(null, null).subscribe((page) => this.claims.set([...page.items]));
  }
}
