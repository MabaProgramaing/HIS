import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { Position } from '../positions/position.models';
import { PositionService } from '../positions/position.service';
import { PromoteEmployeeResult, PromotionHistory } from './promotions.models';
import { PromotionService } from './promotions.service';

@Component({
  selector: 'his-hr-promotions-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, RouterLink, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Promotions</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Promote Employee</h2>

            <form [formGroup]="form" (ngSubmit)="promote()" class="master-data-page__form">
              <label class="master-data-page__field">
                Employee <span aria-hidden="true">*</span>
                <select class="master-data-page__select" formControlName="employeeId">
                  <option [ngValue]="null">Select employee...</option>
                  @for (e of employees(); track e.id) {
                    <option [ngValue]="e.id">{{ e.employeeNumber }} — {{ e.fullName }}</option>
                  }
                </select>
              </label>

              <label class="master-data-page__field">
                New Position <span aria-hidden="true">*</span>
                <select class="master-data-page__select" formControlName="newPositionId">
                  <option [ngValue]="null">Select position...</option>
                  @for (p of positions(); track p.id) {
                    <option [ngValue]="p.id">{{ p.code }} — {{ p.jobName }}</option>
                  }
                </select>
              </label>

              <label class="master-data-page__field">
                New Manager (optional)
                <select class="master-data-page__select" formControlName="newManagerId">
                  <option [ngValue]="null">— (none)</option>
                  @for (e of employees(); track e.id) {
                    <option [ngValue]="e.id">{{ e.fullName }}</option>
                  }
                </select>
              </label>

              <gl-input type="date" label="Effective Date" formControlName="effectiveDate" [required]="true" placeholder="YYYY-MM-DD" />
              <gl-input label="Reason" formControlName="reason" placeholder="optional" />
              <gl-input label="Proposed Salary" type="number" formControlName="proposedSalary" placeholder="optional" />

              @if (form.controls.proposedSalary.value) {
                <gl-input label="Justification" formControlName="justification" placeholder="optional" />
                <gl-input label="Department Budget Amount" type="number" formControlName="departmentBudgetAmount" placeholder="optional" />
              }

              <div class="master-data-page__form-actions">
                <gl-button [loading]="promoting()" [disabled]="form.invalid" (pressed)="promote()">Promote Employee</gl-button>
              </div>
            </form>

            @if (lastResult(); as result) {
              <p>Promotion recorded. New contract created.</p>
              @if (result.compensationChangeRequestId) {
                <p>
                  A compensation change request was also created —
                  <a [routerLink]="['/compensation-requests', result.compensationChangeRequestId]">approve it via Compensation Requests</a>.
                </p>
              }
            }
          </section>

          <section class="master-data-page__card">
            <div class="master-data-page__card-header">
              <h2 class="master-data-page__card-title">Promotion History</h2>
              <label class="master-data-page__field">
                Employee
                <select class="master-data-page__select" [ngModel]="historyEmployeeId()" (ngModelChange)="setHistoryEmployee($event)" [ngModelOptions]="{ standalone: true }">
                  <option [ngValue]="null">All employees</option>
                  @for (e of employees(); track e.id) {
                    <option [ngValue]="e.id">{{ e.fullName }}</option>
                  }
                </select>
              </label>
            </div>

            @if (history().length === 0) {
              <p class="master-data-page__empty">No promotion history yet.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>Employee</th>
                      <th>Position</th>
                      <th>Effective From</th>
                      <th>Effective To</th>
                      <th>Reason</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (h of history(); track h.assignmentId) {
                      <tr>
                        <td>{{ h.employeeName }}</td>
                        <td>{{ h.positionCode }}</td>
                        <td>{{ h.effectiveFrom }}</td>
                        <td>{{ h.effectiveTo ?? '—' }}</td>
                        <td>{{ h.reason ?? '—' }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class PromotionsPage {
  private readonly promotionService = inject(PromotionService);
  private readonly employeeService = inject(EmployeeService);
  private readonly positionService = inject(PositionService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly employees = signal<Employee[]>([]);
  protected readonly positions = signal<Position[]>([]);
  protected readonly history = signal<PromotionHistory[]>([]);
  protected readonly promoting = signal(false);
  protected readonly lastResult = signal<PromoteEmployeeResult | null>(null);
  protected readonly historyEmployeeId = signal<string | null>(null);

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    newPositionId: [null as string | null, Validators.required],
    newManagerId: [null as string | null],
    effectiveDate: ['', Validators.required],
    reason: [''],
    proposedSalary: [null as number | null],
    justification: [''],
    departmentBudgetAmount: [null as number | null],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.positionService.list(null, null, null, null, false, 1, 200).subscribe((page) => this.positions.set([...page.items]));
    this.loadHistory();
  }

  protected promote(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.employeeId || !value.newPositionId) {
      return;
    }

    this.promoting.set(true);

    this.promotionService
      .promote(
        {
          employeeId: value.employeeId,
          newPositionId: value.newPositionId,
          newManagerId: value.newManagerId,
          effectiveDate: value.effectiveDate,
          reason: value.reason || null,
          proposedSalary: value.proposedSalary,
          justification: value.proposedSalary ? value.justification || null : null,
          departmentBudgetAmount: value.proposedSalary ? value.departmentBudgetAmount : null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (result) => {
          this.toastService.success('Promotion recorded.');
          this.lastResult.set(result);
          this.promoting.set(false);
          this.form.reset();
          this.loadHistory();
        },
        error: () => {
          this.toastService.error('Failed to record promotion. The new position must have a strictly higher job grade.');
          this.promoting.set(false);
        },
      });
  }

  protected setHistoryEmployee(employeeId: string | null): void {
    this.historyEmployeeId.set(employeeId);
    this.loadHistory();
  }

  private loadHistory(): void {
    this.promotionService.list(this.historyEmployeeId()).subscribe((page) => this.history.set([...page.items]));
  }
}
