import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { SAFETY_INCIDENT_SEVERITIES, SAFETY_INCIDENT_TYPES, SafetyIncident } from './safety-incidents.models';
import { SafetyIncidentService } from './safety-incidents.service';

@Component({
  selector: 'his-hr-safety-incidents-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, TableModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Safety Incidents</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Report Safety Incident</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="safety-facility-id">
                Facility <span aria-hidden="true">*</span>
                <p-select
                  inputId="safety-facility-id"
                  formControlName="facilityId"
                  [options]="facilities()"
                  optionLabel="name"
                  optionValue="id"
                  placeholder="Select facility..."
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="safety-reported-by-employee-id">
                Reported By <span aria-hidden="true">*</span>
                <p-select
                  inputId="safety-reported-by-employee-id"
                  formControlName="reportedByEmployeeId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  placeholder="Select employee..."
                  [filter]="true"
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="safety-injured-employee-id">
                Injured Employee (optional)
                <p-select
                  inputId="safety-injured-employee-id"
                  formControlName="injuredEmployeeId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  placeholder="— (none)"
                  [showClear]="true"
                  [filter]="true"
                  fluid
                />
              </label>

              <div class="eval-page__row">
                <label class="master-data-page__field" for="safety-incident-type">
                  Incident Type
                  <p-select
                    inputId="safety-incident-type"
                    formControlName="incidentType"
                    [options]="incidentTypes"
                    optionLabel="label"
                    optionValue="value"
                    fluid
                  />
                </label>
                <label class="master-data-page__field" for="safety-severity">
                  Severity
                  <p-select
                    inputId="safety-severity"
                    formControlName="severity"
                    [options]="severities"
                    optionLabel="label"
                    optionValue="value"
                    fluid
                  />
                </label>
              </div>

              <gl-input label="Incident Date/Time" formControlName="incidentDateTime" [required]="true" placeholder="YYYY-MM-DDTHH:MM:SSZ" />
              <gl-input label="Location" formControlName="location" placeholder="optional" />
              <gl-input label="Description" formControlName="description" [required]="true" />
              <gl-input label="Linked Exposure Incident Id" formControlName="linkedExposureIncidentId" placeholder="optional GUID" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">Report Incident</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Incidents</h2>

            <p-table [value]="incidents()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>Facility</th>
                  <th>Type</th>
                  <th>Severity</th>
                  <th>Date/Time</th>
                  <th>Status</th>
                </tr>
              </ng-template>
              <ng-template #body let-i>
                <tr (click)="open(i)" class="master-data-page__row">
                  <td>{{ i.facilityName }}</td>
                  <td>{{ i.incidentType }}</td>
                  <td>{{ i.severity }}</td>
                  <td>{{ i.incidentDateTime }}</td>
                  <td>{{ i.status }}</td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="5" class="master-data-page__empty">No safety incidents yet.</td></tr>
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

  protected readonly incidentTypes = [...SAFETY_INCIDENT_TYPES];
  protected readonly severities = [...SAFETY_INCIDENT_SEVERITIES];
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
          this.toastService.success('Safety incident reported.');
          this.creating.set(false);
          this.router.navigate(['/safety-incidents', id]);
        },
        error: () => {
          this.toastService.error('Failed to report safety incident.');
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
