import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent,
  statusBadgeTone, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { LeaveType } from '../leave-config/leave-config.models';
import { LeaveTypeService } from '../leave-config/leave-config.service';
import { LEAVE_REQUEST_STAGES, LEAVE_REQUEST_STATUSES, LeaveRequest } from './leave-requests.models';
import { LeaveRequestService } from './leave-requests.service';

@Component({
  selector: 'his-hr-leave-requests-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, ButtonComponent, DynamicFormComponent,
    DataTableCellDirective, DataTableComponent, HrNavComponent, TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'leaveRequests.list.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'leaveRequests.list.newSectionTitle' | translate }}</h2>

            <form (ngSubmit)="create()" class="master-data-page__form">
              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="!formState.valid()" (pressed)="create()">{{ 'leaveRequests.list.submit' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <gl-data-table
            [items]="requestRows()"
            [columns]="columns()"
            [lazy]="false"
            [clickableRows]="true"
            [rowKey]="'id'"
            [title]="'leaveRequests.list.requestsSectionTitle' | translate"
            (rowClick)="open($event)"
          >
            <ng-template glCell="status" let-r>
              <span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(r.status)">{{ r.statusLabel }}</span>
            </ng-template>
            <ng-template glCell="stage" let-r>
              {{ r.stageLabel ?? '—' }}
              @if (r.isRoutedThroughWorkflowPlatform) {
                <br /><small>{{ 'leaveRequests.list.routedThroughWorkflowPlatform' | translate }}</small>
              }
            </ng-template>
          </gl-data-table>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class LeaveRequestsPage {
  private readonly leaveRequestService = inject(LeaveRequestService);
  private readonly leaveTypeService = inject(LeaveTypeService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  protected readonly translate = inject(TranslateService);

  protected readonly badgeTone = statusBadgeTone;
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((e) => ({ id: e.id, label: e.fullName })));
  protected readonly leaveTypes = signal<LeaveType[]>([]);
  protected readonly leaveTypeOptions = computed(() => {
    this.translate.currentLang();
    return this.leaveTypes().map((t) => ({
      label: `${t.name} (${this.translate.instant(t.isPaid ? 'leaveRequests.list.paid' : 'leaveRequests.list.unpaid')})`,
      value: t.id,
    }));
  });
  protected readonly leaveTypeFieldOptions = computed<readonly FieldOption[]>(() => this.leaveTypeOptions().map((t) => ({ id: t.value, label: t.label })));
  protected readonly requests = signal<LeaveRequest[]>([]);
  protected readonly requestRows = computed(() => {
    this.translate.currentLang();
    return this.requests().map((r) => ({
      ...r,
      statusLabel: this.lookupLabel(LEAVE_REQUEST_STATUSES, r.status, 'leaveRequests.statuses'),
      stageLabel: r.currentStage ? this.lookupLabel(LEAVE_REQUEST_STAGES, r.currentStage, 'leaveRequests.stages') : null,
    }));
  });
  protected readonly creating = signal(false);

  protected readonly columns = computed<DataTableColumn<LeaveRequest & { statusLabel: string; stageLabel: string | null }>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'employee', header: this.translate.instant('leaveRequests.fields.employee'), alwaysVisible: true, cell: (row) => row.employeeName },
      { key: 'leaveType', header: this.translate.instant('leaveRequests.fields.leaveType'), cell: (row) => row.leaveTypeName },
      { key: 'dates', header: this.translate.instant('leaveRequests.list.columnDates'), cell: (row) => `${row.startDate} – ${row.endDate}` },
      { key: 'days', header: this.translate.instant('leaveRequests.list.columnDays'), cell: (row) => String(row.totalDays) },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
      { key: 'stage', header: this.translate.instant('leaveRequests.list.columnStage'), exportable: false },
    ];
  });

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'employeeId', fieldType: 'select', required: true },
    { key: 'leaveTypeId', fieldType: 'select', required: true },
    { key: 'startDate', fieldType: 'date', required: true },
    { key: 'endDate', fieldType: 'date', required: true },
    { key: 'isHalfDay', fieldType: 'checkbox' },
    { key: 'reason', fieldType: 'textarea' },
    { key: 'attachmentDocumentId', fieldType: 'text' },
  ];

  protected readonly form = buildFormGroup({ id: 'leave-request', fields: LeaveRequestsPage.FIELDS }, { isHalfDay: false });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'leave-request',
      fields: [
        { ...LeaveRequestsPage.FIELDS[0], label: this.translate.instant('leaveRequests.fields.employee'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('leaveRequests.fields.selectEmployee') } },
        { ...LeaveRequestsPage.FIELDS[1], label: this.translate.instant('leaveRequests.fields.leaveType'), props: { options: this.leaveTypeFieldOptions(), placeholder: this.translate.instant('leaveRequests.fields.selectLeaveType') } },
        { ...LeaveRequestsPage.FIELDS[2], label: this.translate.instant('leaveRequests.fields.startDate') },
        { ...LeaveRequestsPage.FIELDS[3], label: this.translate.instant('leaveRequests.fields.endDate') },
        { ...LeaveRequestsPage.FIELDS[4], label: this.translate.instant('leaveRequests.fields.halfDayToggle') },
        { ...LeaveRequestsPage.FIELDS[5], label: this.translate.instant('leaveRequests.fields.reason') },
        { ...LeaveRequestsPage.FIELDS[6], label: this.translate.instant('leaveRequests.fields.attachmentDocumentId'), props: { placeholder: this.translate.instant('leaveRequests.fields.attachmentPlaceholder') } },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.leaveTypeService.list(false).subscribe((types) => this.leaveTypes.set([...types]));
    this.loadRequests();
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.employeeId || !value.leaveTypeId) {
      return;
    }

    this.creating.set(true);

    this.leaveRequestService
      .create(
        {
          employeeId: value.employeeId,
          leaveTypeId: value.leaveTypeId,
          startDate: value.startDate,
          endDate: value.isHalfDay ? value.startDate : value.endDate,
          isHalfDay: value.isHalfDay,
          reason: value.reason || null,
          attachmentDocumentId: value.attachmentDocumentId || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (result) => {
          this.toastService.success(this.translate.instant('leaveRequests.toast.submitted'));
          this.creating.set(false);
          this.router.navigate(['/leave-requests', result.id]);
        },
        error: () => {
          this.toastService.error(this.translate.instant('leaveRequests.toast.submitFailed'));
          this.creating.set(false);
        },
      });
  }

  protected open(request: LeaveRequest): void {
    this.router.navigate(['/leave-requests', request.id]);
  }

  private loadRequests(): void {
    this.leaveRequestService.list(null, null, 1, 50).subscribe((page) => this.requests.set([...page.items]));
  }

  private lookupLabel(entries: ReadonlyArray<{ name: string; translationKey: string }>, name: string, namespace: string): string {
    const match = entries.find((e) => e.name === name);
    return match ? this.translate.instant(`${namespace}.${match.translationKey}`) : name;
  }
}
