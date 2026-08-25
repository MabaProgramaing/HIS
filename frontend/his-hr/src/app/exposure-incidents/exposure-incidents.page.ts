import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { EXPOSURE_TYPES, ExposureIncident } from './exposure-incidents.models';
import { ExposureIncidentService } from './exposure-incidents.service';

@Component({
  selector: 'his-hr-exposure-incidents-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, TableModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Exposure Incidents</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Report Exposure Incident</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="exposure-employee-id">
                Employee <span aria-hidden="true">*</span>
                <p-select
                  inputId="exposure-employee-id"
                  formControlName="employeeId"
                  [options]="employeeOptions()"
                  optionLabel="label"
                  optionValue="value"
                  placeholder="Select employee..."
                  [filter]="true"
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="exposure-exposure-type">
                Exposure Type
                <p-select
                  inputId="exposure-exposure-type"
                  formControlName="exposureType"
                  [options]="exposureTypes"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>

              <gl-input label="Incident Date/Time" formControlName="incidentDateTime" [required]="true" placeholder="YYYY-MM-DDTHH:MM:SSZ" />
              <gl-input label="Description" formControlName="description" [required]="true" />
              <gl-input label="Source Details" formControlName="sourceDetails" placeholder="optional" />
              <gl-input label="Immediate Action Taken" formControlName="immediateActionTaken" [required]="true" />
              <gl-input label="Reported By" formControlName="reportedBy" placeholder="optional" />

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
                  <th>Employee</th>
                  <th>Type</th>
                  <th>Date/Time</th>
                  <th>Status</th>
                </tr>
              </ng-template>
              <ng-template #body let-i>
                <tr (click)="open(i)" class="master-data-page__row">
                  <td>{{ i.employeeName }}</td>
                  <td>{{ i.exposureType }}</td>
                  <td>{{ i.incidentDateTime }}</td>
                  <td>{{ i.status }}</td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="4" class="master-data-page__empty">No exposure incidents yet.</td></tr>
              </ng-template>
            </p-table>
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class ExposureIncidentsPage {
  private readonly incidentService = inject(ExposureIncidentService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly exposureTypes = [...EXPOSURE_TYPES];
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((x) => ({ label: `${x.employeeNumber} — ${x.fullName}`, value: x.id })));
  protected readonly incidents = signal<ExposureIncident[]>([]);
  protected readonly creating = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    exposureType: [0],
    incidentDateTime: ['', Validators.required],
    description: ['', Validators.required],
    sourceDetails: [''],
    immediateActionTaken: ['', Validators.required],
    reportedBy: [''],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadIncidents();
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

    this.incidentService
      .report(
        {
          employeeId: value.employeeId,
          exposureType: value.exposureType,
          incidentDateTime: value.incidentDateTime,
          description: value.description,
          sourceDetails: value.sourceDetails || null,
          immediateActionTaken: value.immediateActionTaken,
          reportedBy: value.reportedBy || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (id) => {
          this.toastService.success('Exposure incident reported.');
          this.creating.set(false);
          this.router.navigate(['/exposure-incidents', id]);
        },
        error: () => {
          this.toastService.error('Failed to report exposure incident.');
          this.creating.set(false);
        },
      });
  }

  protected open(incident: ExposureIncident): void {
    this.router.navigate(['/exposure-incidents', incident.id]);
  }

  private loadIncidents(): void {
    this.incidentService.list(null, null, null).subscribe((page) => this.incidents.set([...page.items]));
  }
}
