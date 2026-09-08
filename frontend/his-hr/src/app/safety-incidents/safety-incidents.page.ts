import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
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
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, TableModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'safetyIncidents.list.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'safetyIncidents.form.title' | translate }}</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="safety-facility-id">
                {{ 'common.facility' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="safety-facility-id"
                  formControlName="facilityId"
                  [options]="facilities()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'safetyIncidents.form.selectFacility' | translate"
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="safety-reported-by-employee-id">
                {{ 'safetyIncidents.form.reportedBy' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="safety-reported-by-employee-id"
                  formControlName="reportedByEmployeeId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  [placeholder]="'safetyIncidents.form.selectEmployee' | translate"
                  [filter]="true"
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="safety-injured-employee-id">
                {{ 'safetyIncidents.form.injuredEmployee' | translate }}
                <p-select
                  inputId="safety-injured-employee-id"
                  formControlName="injuredEmployeeId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  [placeholder]="'safetyIncidents.form.noneOption' | translate"
                  [showClear]="true"
                  [filter]="true"
                  fluid
                />
              </label>

              <div class="eval-page__row">
                <label class="master-data-page__field" for="safety-incident-type">
                  {{ 'safetyIncidents.form.incidentType' | translate }}
                  <p-select
                    inputId="safety-incident-type"
                    formControlName="incidentType"
                    [options]="incidentTypes()"
                    optionLabel="label"
                    optionValue="value"
                    fluid
                  />
                </label>
                <label class="master-data-page__field" for="safety-severity">
                  {{ 'safetyIncidents.form.severity' | translate }}
                  <p-select
                    inputId="safety-severity"
                    formControlName="severity"
                    [options]="severities()"
                    optionLabel="label"
                    optionValue="value"
                    fluid
                  />
                </label>
              </div>

              <gl-input
                [label]="'safetyIncidents.form.incidentDateTime' | translate"
                formControlName="incidentDateTime"
                [required]="true"
                placeholder="YYYY-MM-DDTHH:MM:SSZ"
              />
              <gl-input
                [label]="'safetyIncidents.form.location' | translate"
                formControlName="location"
                [placeholder]="'safetyIncidents.optionalPlaceholder' | translate"
              />
              <gl-input [label]="'safetyIncidents.form.description' | translate" formControlName="description" [required]="true" />
              <gl-input
                [label]="'safetyIncidents.form.linkedExposureIncidentId' | translate"
                formControlName="linkedExposureIncidentId"
                [placeholder]="'safetyIncidents.form.linkedExposureIncidentIdPlaceholder' | translate"
              />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">{{ 'safetyIncidents.form.submit' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'safetyIncidents.list.sectionTitle' | translate }}</h2>

            <p-table [value]="incidents()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.facility' | translate }}</th>
                  <th>{{ 'common.type' | translate }}</th>
                  <th>{{ 'safetyIncidents.list.columnSeverity' | translate }}</th>
                  <th>{{ 'safetyIncidents.list.columnDateTime' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-i>
                <tr (click)="open(i)" class="master-data-page__row">
                  <td>{{ i.facilityName }}</td>
                  <td>{{ incidentTypeLabel(i.incidentType) }}</td>
                  <td>{{ severityLabel(i.severity) }}</td>
                  <td>{{ i.incidentDateTime }}</td>
                  <td><span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(i.status)">{{ statusLabel(i.status) }}</span></td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="5" class="master-data-page__empty">{{ 'safetyIncidents.list.noResults' | translate }}</td></tr>
              </ng-template>
            </p-table>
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
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly incidentTypes = computed(() => {
    this.translate.currentLang();
    return SAFETY_INCIDENT_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`safetyIncidents.types.${t.translationKey}`) }));
  });
  protected readonly severities = computed(() => {
    this.translate.currentLang();
    return SAFETY_INCIDENT_SEVERITIES.map((s) => ({ value: s.value, label: this.translate.instant(`safetyIncidents.severities.${s.translationKey}`) }));
  });
  protected readonly employees = signal<Employee[]>([]);
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly incidents = signal<SafetyIncident[]>([]);
  protected readonly creating = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    facilityId: [null as string | null, Validators.required],
    reportedByEmployeeId: [null as string | null, Validators.required],
    injuredEmployeeId: [null as string | null],
    incidentType: [0],
    severity: [0],
    incidentDateTime: ['', Validators.required],
    location: [''],
    description: ['', Validators.required],
    linkedExposureIncidentId: [''],
  });

  constructor() {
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
          incidentType: value.incidentType,
          severity: value.severity,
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
