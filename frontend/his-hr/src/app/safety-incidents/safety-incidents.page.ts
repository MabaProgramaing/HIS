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
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { SAFETY_INCIDENT_SEVERITIES, SAFETY_INCIDENT_STATUSES, SAFETY_INCIDENT_TYPES, SafetyIncident } from './safety-incidents.models';
import { SafetyIncidentService } from './safety-incidents.service';

@Component({
  selector: 'his-hr-safety-incidents-page',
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
        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'safetyIncidents.form.title' | translate }}</h2>

            <form (ngSubmit)="create()" class="master-data-page__form">
              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="!formState.valid()" (pressed)="create()">{{ 'safetyIncidents.form.submit' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <gl-data-table
              [items]="incidents()"
              [columns]="columns()"
              [lazy]="false"
              [clickableRows]="true"
              [rowKey]="'id'"
              [title]="'safetyIncidents.list.sectionTitle' | translate"
              (rowClick)="open($event)"
            >
              <ng-template glCell="status" let-i>
                <span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(i.status)">{{ statusLabel(i.status) }}</span>
              </ng-template>
            </gl-data-table>
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class SafetyIncidentsPage {
  private readonly incidentService = inject(SafetyIncidentService);
  private readonly employeeService = inject(EmployeeService);
  private readonly facilityService = inject(FacilityService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly incidentTypes = computed(() => {
    this.translate.currentLang();
    return SAFETY_INCIDENT_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`safetyIncidents.types.${t.translationKey}`) }));
  });
  protected readonly incidentTypeFieldOptions = computed<readonly FieldOption[]>(() => this.incidentTypes().map((t) => ({ id: String(t.value), label: t.label })));
  protected readonly severities = computed(() => {
    this.translate.currentLang();
    return SAFETY_INCIDENT_SEVERITIES.map((s) => ({ value: s.value, label: this.translate.instant(`safetyIncidents.severities.${s.translationKey}`) }));
  });
  protected readonly severityFieldOptions = computed<readonly FieldOption[]>(() => this.severities().map((s) => ({ id: String(s.value), label: s.label })));
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((e) => ({ id: e.id, label: e.fullName })));
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly facilityFieldOptions = computed<readonly FieldOption[]>(() => this.facilities().map((f) => ({ id: f.id, label: f.name })));
  protected readonly incidents = signal<SafetyIncident[]>([]);
  protected readonly creating = signal(false);

  protected readonly columns = computed<DataTableColumn<SafetyIncident>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'facility', header: this.translate.instant('common.facility'), alwaysVisible: true, cell: (i) => i.facilityName },
      { key: 'type', header: this.translate.instant('common.type'), cell: (i) => this.incidentTypeLabel(i.incidentType) },
      { key: 'severity', header: this.translate.instant('safetyIncidents.list.columnSeverity'), cell: (i) => this.severityLabel(i.severity) },
      { key: 'dateTime', header: this.translate.instant('safetyIncidents.list.columnDateTime'), cell: (i) => i.incidentDateTime },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'facilityId', fieldType: 'select', required: true },
    { key: 'reportedByEmployeeId', fieldType: 'select', required: true },
    { key: 'injuredEmployeeId', fieldType: 'select' },
    { key: 'incidentType', fieldType: 'select' },
    { key: 'severity', fieldType: 'select' },
    { key: 'incidentDateTime', fieldType: 'text', required: true },
    { key: 'location', fieldType: 'text' },
    { key: 'description', fieldType: 'textarea', required: true },
    { key: 'linkedExposureIncidentId', fieldType: 'text' },
  ];

  protected readonly form = buildFormGroup({ id: 'safety-incident', fields: SafetyIncidentsPage.FIELDS }, { incidentType: '0', severity: '0' });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'safety-incident',
      fields: [
        { ...SafetyIncidentsPage.FIELDS[0], label: this.translate.instant('common.facility'), props: { options: this.facilityFieldOptions(), placeholder: this.translate.instant('safetyIncidents.form.selectFacility') } },
        { ...SafetyIncidentsPage.FIELDS[1], label: this.translate.instant('safetyIncidents.form.reportedBy'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('safetyIncidents.form.selectEmployee') } },
        { ...SafetyIncidentsPage.FIELDS[2], label: this.translate.instant('safetyIncidents.form.injuredEmployee'), props: { options: this.employeeFieldOptions(), filter: true, showClear: true, placeholder: this.translate.instant('safetyIncidents.form.noneOption') } },
        { ...SafetyIncidentsPage.FIELDS[3], label: this.translate.instant('safetyIncidents.form.incidentType'), props: { options: this.incidentTypeFieldOptions() } },
        { ...SafetyIncidentsPage.FIELDS[4], label: this.translate.instant('safetyIncidents.form.severity'), props: { options: this.severityFieldOptions() } },
        { ...SafetyIncidentsPage.FIELDS[5], label: this.translate.instant('safetyIncidents.form.incidentDateTime'), props: { placeholder: 'YYYY-MM-DDTHH:MM:SSZ' } },
        { ...SafetyIncidentsPage.FIELDS[6], label: this.translate.instant('safetyIncidents.form.location'), props: { placeholder: this.translate.instant('safetyIncidents.optionalPlaceholder') } },
        { ...SafetyIncidentsPage.FIELDS[7], label: this.translate.instant('safetyIncidents.form.description') },
        { ...SafetyIncidentsPage.FIELDS[8], label: this.translate.instant('safetyIncidents.form.linkedExposureIncidentId'), props: { placeholder: this.translate.instant('safetyIncidents.form.linkedExposureIncidentIdPlaceholder') } },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.loadIncidents();
  }

  protected incidentTypeLabel(typeName: string): string {
    const match = SAFETY_INCIDENT_TYPES.find((t) => t.name === typeName);
    return match ? this.translate.instant(`safetyIncidents.types.${match.translationKey}`) : typeName;
  }

  protected severityLabel(severityName: string): string {
    const match = SAFETY_INCIDENT_SEVERITIES.find((s) => s.name === severityName);
    return match ? this.translate.instant(`safetyIncidents.severities.${match.translationKey}`) : severityName;
  }

  protected statusLabel(status: string): string {
    const match = SAFETY_INCIDENT_STATUSES.find((s) => s.name === status);
    return match ? this.translate.instant(`safetyIncidents.statuses.${match.translationKey}`) : status;
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.facilityId || !value.reportedByEmployeeId) {
      return;
    }

    this.creating.set(true);

    this.incidentService
      .report(
        {
          facilityId: value.facilityId,
          orgUnitId: null,
          reportedByEmployeeId: value.reportedByEmployeeId,
          injuredEmployeeId: value.injuredEmployeeId,
          incidentType: Number(value.incidentType),
          severity: Number(value.severity),
          incidentDateTime: value.incidentDateTime,
          location: value.location || null,
          description: value.description,
          linkedExposureIncidentId: value.linkedExposureIncidentId || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (id) => {
          this.toastService.success(this.translate.instant('safetyIncidents.toast.reported'));
          this.creating.set(false);
          this.router.navigate(['/safety-incidents', id]);
        },
        error: () => {
          this.toastService.error(this.translate.instant('safetyIncidents.toast.reportFailed'));
          this.creating.set(false);
        },
      });
  }

  protected open(incident: SafetyIncident): void {
    this.router.navigate(['/safety-incidents', incident.id]);
  }

  private loadIncidents(): void {
    this.incidentService.list(null, null, null).subscribe((page) => this.incidents.set([...page.items]));
  }
}
