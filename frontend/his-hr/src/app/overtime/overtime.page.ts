import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { EssService } from '../ess/ess.service';
import { OVERTIME_STATUSES, OVERTIME_TYPES, OvertimeRequest } from './overtime.models';
import { OvertimeService } from './overtime.service';

@Component({
  selector: 'his-hr-overtime-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, DynamicFormComponent, FormsModule, HrNavComponent, TranslatePipe],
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

            <form (ngSubmit)="create()" class="master-data-page__form">
              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="!formState.valid()" (pressed)="create()">{{ 'overtime.form.createButton' | translate }}</gl-button>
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
                            <gl-input [multiline]="true" [label]="'overtime.list.comments' | translate" [(ngModel)]="commentsInput" [ngModelOptions]="{ standalone: true }" />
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
  protected readonly translate = inject(TranslateService);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly types = computed(() => {
    this.translate.currentLang();
    return OVERTIME_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`overtime.types.${t.translationKey}`) }));
  });
  protected readonly typeFieldOptions = computed<readonly FieldOption[]>(() => this.types().map((t) => ({ id: String(t.value), label: t.label })));
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((e) => ({ id: e.id, label: e.fullName })));
  protected readonly requests = signal<OvertimeRequest[]>([]);
  protected readonly creating = signal(false);
  protected readonly expandedId = signal<string | null>(null);
  protected readonly myEmployeeId = signal<string | null>(null);
  protected readonly myEmployeeName = signal<string | null>(null);

  protected commentsInput = '';

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'employeeId', fieldType: 'select', required: true },
    { key: 'requestedByEmployeeId', fieldType: 'select', required: true },
    { key: 'type', fieldType: 'select', required: true },
    { key: 'overtimeDate', fieldType: 'date', required: true },
    { key: 'requestedHours', fieldType: 'number', required: true },
    { key: 'reason', fieldType: 'textarea' },
  ];

  protected readonly form = buildFormGroup({ id: 'overtime', fields: OvertimePage.FIELDS }, { type: '1', requestedHours: 1 });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'overtime',
      fields: [
        { ...OvertimePage.FIELDS[0], label: this.translate.instant('overtime.employee'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('overtime.selectEmployee') } },
        { ...OvertimePage.FIELDS[1], label: this.translate.instant('overtime.form.requestedBy'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('overtime.selectEmployee') } },
        { ...OvertimePage.FIELDS[2], label: this.translate.instant('common.type'), props: { options: this.typeFieldOptions() } },
        { ...OvertimePage.FIELDS[3], label: this.translate.instant('overtime.form.overtimeDate') },
        { ...OvertimePage.FIELDS[4], label: this.translate.instant('overtime.form.requestedHours') },
        { ...OvertimePage.FIELDS[5], label: this.translate.instant('overtime.form.reason') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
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
          type: Number(value.type),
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
          this.form.reset({ type: '1', requestedHours: 1 });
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
