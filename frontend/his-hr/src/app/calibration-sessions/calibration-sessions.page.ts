import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, DataTableComponent, ToastService, type DataTableColumn, statusBadgeTone } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { PerformanceReviewCycle } from '../performance-review-cycles/performance-review-cycles.models';
import { PerformanceReviewCycleService } from '../performance-review-cycles/performance-review-cycles.service';
import { CALIBRATION_SESSION_STATUSES, CalibrationSession } from './calibration-sessions.models';
import { CalibrationSessionService } from './calibration-sessions.service';

@Component({
  selector: 'his-hr-calibration-sessions-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, DynamicFormComponent, DataTableComponent, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'calibrationSessions.list.newSessionCardTitle' | translate }}</h2>

            <form (ngSubmit)="create()" class="master-data-page__form">
              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="!formState.valid()" (pressed)="create()">
                  {{ 'calibrationSessions.list.createSession' | translate }}
                </gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <gl-data-table
              [items]="sessions()"
              [columns]="columns()"
              [lazy]="false"
              [clickableRows]="true"
              [rowKey]="'id'"
              [title]="'calibrationSessions.list.sessionsCardTitle' | translate"
              (rowClick)="open($event)"
            />
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class CalibrationSessionsPage {
  private readonly sessionService = inject(CalibrationSessionService);
  private readonly cycleService = inject(PerformanceReviewCycleService);
  private readonly employeeService = inject(EmployeeService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);

  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((e) => ({ id: e.id, label: e.fullName })));
  protected readonly cycles = signal<PerformanceReviewCycle[]>([]);
  protected readonly cycleFieldOptions = computed<readonly FieldOption[]>(() => this.cycles().map((c) => ({ id: c.id, label: c.name })));
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly facilityFieldOptions = computed<readonly FieldOption[]>(() => this.facilities().map((f) => ({ id: f.id, label: f.name })));
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly orgUnitFieldOptions = computed<readonly FieldOption[]>(() => this.orgUnits().map((u) => ({ id: u.id, label: u.name })));
  protected readonly sessions = signal<CalibrationSession[]>([]);
  protected readonly creating = signal(false);

  protected readonly columns = computed<DataTableColumn<CalibrationSession>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'name', header: this.translate.instant('common.name'), alwaysVisible: true, cell: (s) => s.name },
      { key: 'cycle', header: this.translate.instant('calibrationSessions.list.columnCycle'), cell: (s) => s.cycleName },
      { key: 'calibrator', header: this.translate.instant('calibrationSessions.list.calibrator'), cell: (s) => s.calibratorName },
      { key: 'status', header: this.translate.instant('common.status'), cell: (s) => this.translate.instant(this.statusKey(s.status)), tone: (s) => statusBadgeTone(s.status) },
    ];
  });

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'cycleId', fieldType: 'select', required: true },
    { key: 'name', fieldType: 'text', required: true },
    { key: 'calibratorId', fieldType: 'select', required: true },
    { key: 'facilityId', fieldType: 'select' },
    { key: 'orgUnitId', fieldType: 'select' },
  ];

  protected readonly form = buildFormGroup({ id: 'calibration-session', fields: CalibrationSessionsPage.FIELDS });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'calibration-session',
      fields: [
        { ...CalibrationSessionsPage.FIELDS[0], label: this.translate.instant('calibrationSessions.list.reviewCycle'), props: { options: this.cycleFieldOptions(), placeholder: this.translate.instant('calibrationSessions.list.selectCycle') } },
        { ...CalibrationSessionsPage.FIELDS[1], label: this.translate.instant('common.name') },
        { ...CalibrationSessionsPage.FIELDS[2], label: this.translate.instant('calibrationSessions.list.calibrator'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('calibrationSessions.list.selectCalibrator') } },
        { ...CalibrationSessionsPage.FIELDS[3], label: this.translate.instant('calibrationSessions.list.facilityOptional'), props: { options: this.facilityFieldOptions(), showClear: true, placeholder: this.translate.instant('calibrationSessions.list.allFacilities') } },
        { ...CalibrationSessionsPage.FIELDS[4], label: this.translate.instant('calibrationSessions.list.orgUnitOptional'), props: { options: this.orgUnitFieldOptions(), showClear: true, placeholder: this.translate.instant('calibrationSessions.list.allOrgUnits') } },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.cycleService.list(null, 1, 200).subscribe((page) => this.cycles.set([...page.items]));
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));

    this.form.controls['facilityId'].valueChanges.subscribe((facilityId) => {
      this.form.controls['orgUnitId'].setValue(null);
      this.orgUnits.set([]);

      if (facilityId) {
        this.orgUnitService.list(facilityId, null, false, 1, 200).subscribe((page) => this.orgUnits.set([...page.items]));
      }
    });

    this.loadSessions();
  }

  protected statusKey(status: string): string {
    const match = CALIBRATION_SESSION_STATUSES.find((s) => s.name === status);
    return match ? `calibrationSessions.statuses.${match.translationKey}` : status;
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.cycleId || !value.calibratorId) {
      return;
    }

    this.creating.set(true);

    this.sessionService.create({ ...value, cycleId: value.cycleId, calibratorId: value.calibratorId }, crypto.randomUUID()).subscribe({
      next: (id) => {
        this.toastService.success(this.translate.instant('calibrationSessions.toast.created'));
        this.creating.set(false);
        this.router.navigate(['/calibration-sessions', id]);
      },
      error: () => {
        this.toastService.error(this.translate.instant('calibrationSessions.toast.createFailed'));
        this.creating.set(false);
      },
    });
  }

  protected open(session: CalibrationSession): void {
    this.router.navigate(['/calibration-sessions', session.id]);
  }

  private loadSessions(): void {
    this.sessionService.list(null, null).subscribe((page) => this.sessions.set([...page.items]));
  }
}
