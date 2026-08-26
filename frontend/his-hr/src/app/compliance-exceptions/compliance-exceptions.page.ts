import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { COMPLIANCE_EXCEPTION_STATUSES, ComplianceException } from './compliance-exception.models';
import { ComplianceExceptionService } from './compliance-exception.service';

@Component({
  selector: 'his-hr-compliance-exceptions-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Compliance Exceptions</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">New Compliance Exception</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <gl-input label="Requirement" formControlName="requirement" [required]="true" placeholder="e.g. Annual fire-safety training" />
              <gl-input label="Reason" formControlName="reason" [required]="true" />

              <label class="master-data-page__field">
                Approver <span class="master-data-page__required" aria-hidden="true">*</span>
                <select class="master-data-page__select" formControlName="approverEmployeeId">
                  <option [ngValue]="null">Select employee...</option>
                  @for (employee of employees(); track employee.id) {
                    <option [ngValue]="employee.id">{{ employee.fullName }} ({{ employee.employeeNumber }})</option>
                  }
                </select>
              </label>

              <gl-input label="Risk Description" formControlName="riskDescription" />
              <gl-input label="Compensating Control" formControlName="compensatingControl" />

              <gl-input label="Start Date" type="text" placeholder="YYYY-MM-DD" formControlName="startDate" [required]="true" />
              <gl-input label="Expiration Date" type="text" placeholder="YYYY-MM-DD" formControlName="expirationDate" [required]="true" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">Add Exception</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <div class="master-data-page__card-header">
              <h2 class="master-data-page__card-title">Compliance Exceptions</h2>
              <label class="master-data-page__field">
                Status
                <select class="master-data-page__select" [ngModel]="status()" (ngModelChange)="onStatusChange($event)">
                  <option [ngValue]="null">All statuses</option>
                  @for (s of statuses; track s) {
                    <option [ngValue]="s">{{ s }}</option>
                  }
                </select>
              </label>
            </div>

            @if (exceptions().length === 0) {
              <p class="master-data-page__empty">No compliance exceptions found.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>Requirement</th>
                      <th>Approver</th>
                      <th>Start</th>
                      <th>Expiration</th>
                      <th>Status</th>
                      <th class="master-data-page__actions-col">Actions</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (exception of exceptions(); track exception.id) {
                      <tr>
                        <td>
                          {{ exception.requirement }}
                          @if (exception.riskDescription) {
                            <br /><span style="color: var(--gl-color-text-muted); font-size: var(--gl-font-size-sm);">Risk: {{ exception.riskDescription }}</span>
                          }
                        </td>
                        <td>{{ exception.approverEmployeeName }}</td>
                        <td class="master-data-page__code">{{ exception.startDate }}</td>
                        <td class="master-data-page__code">{{ exception.expirationDate }}</td>
                        <td>
                          <span class="dashboard-page__badge" [class.dashboard-page__badge--danger]="exception.status === 'Active'">
                            {{ exception.status }}
                          </span>
                          @if (exception.status === 'Revoked' && exception.revocationReason) {
                            <br /><span style="color: var(--gl-color-text-muted); font-size: var(--gl-font-size-sm);">{{ exception.revocationReason }}</span>
                          }
                        </td>
                        <td class="master-data-page__actions-col">
                          @if (exception.status === 'Active') {
                            @if (revokingId() === exception.id) {
                              <div style="display: flex; align-items: center; gap: var(--gl-space-2);">
                                <gl-input
                                  placeholder="Revocation reason"
                                  [ngModel]="revokeReasonInput()"
                                  [ngModelOptions]="{ standalone: true }"
                                  (ngModelChange)="revokeReasonInput.set($event)"
                                />
                                <gl-button
                                  variant="danger"
                                  [disabled]="!revokeReasonInput().trim()"
                                  [loading]="revoking()"
                                  (pressed)="confirmRevoke(exception.id)"
                                >
                                  Confirm
                                </gl-button>
                                <gl-button variant="ghost" (pressed)="cancelRevoke()">Cancel</gl-button>
                              </div>
                            } @else {
                              <gl-button variant="ghost" (pressed)="startRevoke(exception.id)">Revoke</gl-button>
                            }
                          }
                        </td>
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
  styleUrl: '../public-holidays/public-holidays.page.scss',
})
export class ComplianceExceptionsPage {
  private readonly complianceExceptionService = inject(ComplianceExceptionService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly statuses = COMPLIANCE_EXCEPTION_STATUSES;
  protected readonly employees = signal<Employee[]>([]);
  protected readonly exceptions = signal<ComplianceException[]>([]);
  protected readonly status = signal<string | null>(null);
  protected readonly creating = signal(false);
  protected readonly revoking = signal(false);
  protected readonly revokingId = signal<string | null>(null);
  protected readonly revokeReasonInput = signal('');

  protected readonly form = this.formBuilder.nonNullable.group({
    requirement: ['', Validators.required],
    reason: ['', Validators.required],
    approverEmployeeId: [null as string | null, Validators.required],
    riskDescription: [null as string | null],
    compensatingControl: [null as string | null],
    startDate: ['', Validators.required],
    expirationDate: ['', Validators.required],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadExceptions();
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (value.approverEmployeeId === null) {
      return;
    }

    this.creating.set(true);

    this.complianceExceptionService
      .create({
        requirement: value.requirement,
        reason: value.reason,
        approverEmployeeId: value.approverEmployeeId,
        riskDescription: value.riskDescription,
        compensatingControl: value.compensatingControl,
        startDate: value.startDate,
        expirationDate: value.expirationDate,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Compliance exception created.');
          this.form.reset();
          this.creating.set(false);
          this.loadExceptions();
        },
        error: () => {
          this.toastService.error('Failed to create compliance exception.');
          this.creating.set(false);
        },
      });
  }

  protected onStatusChange(value: string | null): void {
    this.status.set(value);
    this.loadExceptions();
  }

  protected startRevoke(id: string): void {
    this.revokingId.set(id);
    this.revokeReasonInput.set('');
  }

  protected cancelRevoke(): void {
    this.revokingId.set(null);
    this.revokeReasonInput.set('');
  }

  protected confirmRevoke(id: string): void {
    const reason = this.revokeReasonInput().trim();

    if (!reason) {
      return;
    }

    this.revoking.set(true);

    this.complianceExceptionService.revoke(id, reason).subscribe({
      next: () => {
        this.toastService.success('Compliance exception revoked.');
        this.revoking.set(false);
        this.cancelRevoke();
        this.loadExceptions();
      },
      error: () => {
        this.toastService.error('Failed to revoke compliance exception.');
        this.revoking.set(false);
      },
    });
  }

  private loadExceptions(): void {
    this.complianceExceptionService.list(this.status(), 1, 100).subscribe({
      next: (page) => this.exceptions.set([...page.items]),
      error: () => this.toastService.error('Failed to load compliance exceptions.'),
    });
  }
}
