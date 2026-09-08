import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { EssService } from '../ess/ess.service';
import { OVERTIME_STATUSES, OVERTIME_TYPES, OvertimeRequest } from './overtime.models';
import { OvertimeService } from './overtime.service';

@Component({
  selector: 'his-hr-overtime-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, SelectModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'overtime.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'overtime.form.newTitle' | translate }}</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="overtime-employee">
                {{ 'overtime.employee' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="overtime-employee"
                  formControlName="employeeId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  [placeholder]="'overtime.selectEmployee' | translate"
                  [filter]="true"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="overtime-requested-by">
                {{ 'overtime.form.requestedBy' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="overtime-requested-by"
                  formControlName="requestedByEmployeeId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  [placeholder]="'overtime.selectEmployee' | translate"
                  [filter]="true"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="overtime-type">
                {{ 'common.type' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="overtime-type"
                  formControlName="type"
                  [options]="types()"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>
              <gl-input [label]="'overtime.form.overtimeDate' | translate" type="date" placeholder="YYYY-MM-DD" formControlName="overtimeDate" [required]="true" />
              <gl-input [label]="'overtime.form.requestedHours' | translate" type="number" formControlName="requestedHours" [required]="true" />
              <gl-input [label]="'overtime.form.reason' | translate" formControlName="reason" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">{{ 'overtime.form.createButton' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'overtime.list.title' | translate }}</h2>

            @if (requests().length === 0) {
              <p class="master-data-page__empty">{{ 'overtime.list.empty' | translate }}</p>
            } @else {
              <div class="eval-page__list">
                @for (r of requests(); track r.id) {
                  <div class="eval-page__item">
                    <button type="button" class="eval-page__item-header" (click)="toggleExpanded(r.id)">
                      <span>{{ r.employeeName }}</span>
                      <span>{{ r.overtimeDate }} — {{ overtimeTypeLabel(r.type) }}</span>
                      <span>{{ r.requestedHours }}h</span>
                      <span class="eval-page__status-badge" [class]="'eval-page__status-badge--' + badgeTone(r.status)">{{ overtimeStatusLabel(r.status) }}</span>
                    </button>

                    @if (expandedId() === r.id) {
                      <div class="eval-page__item-body">
                        @if (r.reason) { <p>{{ translate.instant('overtime.list.reason', { reason: r.reason }) }}</p> }
                        @if (r.approverName) { <p>{{ translate.instant('overtime.list.decidedBy', { approverName: r.approverName }) }}@if (r.approvalComments) { — {{ r.approvalComments }} }</p> }
                        @if (r.validatedActualMinutes !== null) { <p>{{ translate.instant('overtime.list.validatedActual', { minutes: r.validatedActualMinutes }) }}</p> }

                        @if (r.status === 'Pending') {
                          <p>{{ 'overtime.list.approver' | translate }} <strong>{{ myEmployeeName() ?? '—' }}</strong></p>
                          @if (!myEmployeeId()) {
                            <p>{{ 'overtime.list.approverNotLinked' | translate }}</p>
                          }
                          <div class="eval-page__row">
                            <gl-input [label]="'overtime.list.comments' | translate" [(ngModel)]="commentsInput" [ngModelOptions]="{ standalone: true }" />
                          </div>
                          <div class="eval-page__actions">
                            <gl-button [disabled]="!myEmployeeId()" (pressed)="approve(r)">{{ 'overtime.list.approveButton' | translate }}</gl-button>
                            <gl-button variant="danger" [disabled]="!myEmployeeId()" (pressed)="reject(r)">{{ 'overtime.list.rejectButton' | translate }}</gl-button>
                          </div>
                        }

                        @if (r.status === 'Approved') {
                          <div class="eval-page__actions">
                            <gl-button (pressed)="validate(r)">{{ 'overtime.list.validateButton' | translate }}</gl-button>
                          </div>
                        }
                      </div>
                    }
                  </div>
                }
              </div>
            }
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../oppe/oppe.page.scss',
})
export class OvertimePage {
  private readonly overtimeService = inject(OvertimeService);
  private readonly employeeService = inject(EmployeeService);
  private readonly essService = inject(EssService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly translate = inject(TranslateService);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly types = computed(() => {
    this.translate.currentLang();
    return OVERTIME_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`overtime.types.${t.translationKey}`) }));
  });
  protected readonly employees = signal<Employee[]>([]);
  protected readonly requests = signal<OvertimeRequest[]>([]);
  protected readonly creating = signal(false);
  protected readonly expandedId = signal<string | null>(null);
  protected readonly myEmployeeId = signal<string | null>(null);
  protected readonly myEmployeeName = signal<string | null>(null);

  protected commentsInput = '';

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    requestedByEmployeeId: [null as string | null, Validators.required],
    type: [1, Validators.required],
    overtimeDate: ['', Validators.required],
    requestedHours: [1, Validators.required],
    reason: [null as string | null],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.essService.getProfile().subscribe({
      next: (me) => {
        this.myEmployeeId.set(me.id);
        this.myEmployeeName.set(me.fullName);
      },
      error: () => {
        this.myEmployeeId.set(null);
        this.myEmployeeName.set(null);
      },
    });
    this.loadRequests();
  }

  protected overtimeTypeLabel(name: string): string {
    const type = OVERTIME_TYPES.find((t) => t.label === name);
    return type ? this.translate.instant(`overtime.types.${type.translationKey}`) : name;
  }

  protected overtimeStatusLabel(name: string): string {
    const status = OVERTIME_STATUSES.find((s) => s.name === name);
    return status ? this.translate.instant(`overtime.statuses.${status.translationKey}`) : name;
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.employeeId || !value.requestedByEmployeeId) {
      return;
    }

    this.creating.set(true);

    this.overtimeService
      .create(
        {
          employeeId: value.employeeId,
          requestedByEmployeeId: value.requestedByEmployeeId,
          type: value.type,
          overtimeDate: value.overtimeDate,
          requestedHours: value.requestedHours,
          reason: value.reason,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('overtime.toast.created'));
          this.creating.set(false);
          this.form.reset({ type: 1, requestedHours: 1 });
          this.loadRequests();
        },
        error: () => {
          this.toastService.error(this.translate.instant('overtime.toast.createFailed'));
          this.creating.set(false);
        },
      });
  }

  protected toggleExpanded(id: string): void {
    this.expandedId.set(this.expandedId() === id ? null : id);
    this.commentsInput = '';
  }

  protected approve(request: OvertimeRequest): void {
    const approverId = this.myEmployeeId();

    if (!approverId) {
      return;
    }

    this.overtimeService.approve(request.id, approverId, this.commentsInput || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('overtime.toast.approved'));
        this.loadRequests();
      },
      error: () => this.toastService.error(this.translate.instant('overtime.toast.approveFailed')),
    });
  }

  protected reject(request: OvertimeRequest): void {
    const approverId = this.myEmployeeId();

    if (!approverId) {
      return;
    }

    this.overtimeService.reject(request.id, approverId, this.commentsInput || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('overtime.toast.rejected'));
        this.expandedId.set(null);
        this.loadRequests();
      },
      error: () => this.toastService.error(this.translate.instant('overtime.toast.rejectFailed')),
    });
  }

  protected validate(request: OvertimeRequest): void {
    this.overtimeService.validate(request.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('overtime.toast.validated'));
        this.loadRequests();
      },
      error: () => this.toastService.error(this.translate.instant('overtime.toast.validateFailed')),
    });
  }

  private loadRequests(): void {
    this.overtimeService.list(null, null).subscribe((requests) => this.requests.set([...requests]));
  }
}
