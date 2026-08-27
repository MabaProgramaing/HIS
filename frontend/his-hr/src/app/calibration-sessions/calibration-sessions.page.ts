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
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { PerformanceReviewCycle } from '../performance-review-cycles/performance-review-cycles.models';
import { PerformanceReviewCycleService } from '../performance-review-cycles/performance-review-cycles.service';
import { CalibrationSession } from './calibration-sessions.models';
import { CalibrationSessionService } from './calibration-sessions.service';

@Component({
  selector: 'his-hr-calibration-sessions-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, TableModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Calibration Sessions</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">New Calibration Session</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="calibration-cycle-id">
                Review Cycle <span aria-hidden="true">*</span>
                <p-select
                  inputId="calibration-cycle-id"
                  formControlName="cycleId"
                  [options]="cycles()"
                  optionLabel="name"
                  optionValue="id"
                  placeholder="Select cycle..."
                  fluid
                />
              </label>

              <gl-input label="Name" formControlName="name" [required]="true" />

              <label class="master-data-page__field" for="calibration-calibrator-id">
                Calibrator <span aria-hidden="true">*</span>
                <p-select
                  inputId="calibration-calibrator-id"
                  formControlName="calibratorId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  placeholder="Select calibrator..."
                  [filter]="true"
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="calibration-facility-id">
                Facility (blank = all facilities)
                <p-select
                  inputId="calibration-facility-id"
                  formControlName="facilityId"
                  [options]="facilities()"
                  optionLabel="name"
                  optionValue="id"
                  placeholder="All facilities"
                  [showClear]="true"
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="calibration-org-unit-id">
                Org Unit (blank = all org units)
                <p-select
                  inputId="calibration-org-unit-id"
                  formControlName="orgUnitId"
                  [options]="orgUnits()"
                  optionLabel="name"
                  optionValue="id"
                  placeholder="All org units"
                  [showClear]="true"
                  fluid
                />
              </label>

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">Create Session</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Sessions</h2>

            <p-table [value]="sessions()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>Name</th>
                  <th>Cycle</th>
                  <th>Calibrator</th>
                  <th>Status</th>
                </tr>
              </ng-template>
              <ng-template #body let-s>
                <tr (click)="open(s)" class="master-data-page__row">
                  <td>{{ s.name }}</td>
                  <td>{{ s.cycleName }}</td>
                  <td>{{ s.calibratorName }}</td>
                  <td>{{ s.status }}</td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="4" class="master-data-page__empty">No calibration sessions yet.</td></tr>
              </ng-template>
            </p-table>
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
  private readonly formBuilder = inject(FormBuilder);

  protected readonly employees = signal<Employee[]>([]);
  protected readonly cycles = signal<PerformanceReviewCycle[]>([]);
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly sessions = signal<CalibrationSession[]>([]);
  protected readonly creating = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    cycleId: [null as string | null, Validators.required],
    name: ['', Validators.required],
    calibratorId: [null as string | null, Validators.required],
    facilityId: [null as string | null],
    orgUnitId: [null as string | null],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.cycleService.list(null, 1, 200).subscribe((page) => this.cycles.set([...page.items]));
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));

    this.form.controls.facilityId.valueChanges.subscribe((facilityId) => {
      this.form.controls.orgUnitId.setValue(null);
      this.orgUnits.set([]);

      if (facilityId) {
        this.orgUnitService.list(facilityId, null, false, 1, 200).subscribe((page) => this.orgUnits.set([...page.items]));
      }
    });

    this.loadSessions();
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
        this.toastService.success('Calibration session created.');
        this.creating.set(false);
        this.router.navigate(['/calibration-sessions', id]);
      },
      error: () => {
        this.toastService.error('Failed to create calibration session.');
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
