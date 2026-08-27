import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { EmployeeShiftAssignment, SHIFT_TYPES, Shift, WEEKDAYS } from './shift.models';
import { ShiftService } from './shift.service';

type ShiftsTab = 'templates' | 'assignments';

@Component({
  selector: 'his-hr-shifts-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    ReactiveFormsModule,
    FormsModule,
    CheckboxModule,
    SelectModule,
    TableModule,
    TabsModule,
    TagModule,
    HrNavComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Shift Management</h1>

        <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)" class="master-data-page__tabs">
          <p-tablist>
            <p-tab value="templates">Shift Templates</p-tab>
            <p-tab value="assignments">Employee Assignments</p-tab>
          </p-tablist>
        </p-tabs>

        @if (activeTab() === 'templates') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">New Shift</h2>

              <form [formGroup]="shiftForm" (ngSubmit)="createShift()" class="master-data-page__form">
                <label class="master-data-page__field" for="shift-facility">
                  Facility <span aria-hidden="true">*</span>
                  <p-select
                    inputId="shift-facility"
                    formControlName="facilityId"
                    [options]="facilities()"
                    optionLabel="name"
                    optionValue="id"
                    placeholder="Select facility..."
                    fluid
                  />
                </label>
                <gl-input label="Code" formControlName="code" [required]="true" placeholder="e.g. DAY-8" />
                <gl-input label="Name" formControlName="name" [required]="true" placeholder="e.g. Day Shift" />
                <label class="master-data-page__field" for="shift-type">
                  Type <span aria-hidden="true">*</span>
                  <p-select
                    inputId="shift-type"
                    formControlName="type"
                    [options]="types"
                    optionLabel="label"
                    optionValue="value"
                    fluid
                  />
                </label>
                <div class="eval-page__row">
                  <gl-input label="Start Time" type="text" placeholder="HH:mm:ss" formControlName="startTime" [required]="true" />
                  <gl-input label="End Time" type="text" placeholder="HH:mm:ss" formControlName="endTime" [required]="true" />
                </div>
                <label class="master-data-page__field" for="shift-crosses-midnight">
                  <p-checkbox inputId="shift-crosses-midnight" [binary]="true" formControlName="crossesMidnight" />
                  Crosses midnight
                </label>
                <div class="eval-page__row">
                  <gl-input label="Break (minutes)" type="number" formControlName="breakMinutes" />
                  <gl-input label="Grace Period (minutes)" type="number" formControlName="gracePeriodMinutes" />
                </div>
                <div class="eval-page__row">
                  <gl-input label="Minimum Hours" type="number" formControlName="minimumHours" [required]="true" />
                  <gl-input label="Maximum Hours" type="number" formControlName="maximumHours" [required]="true" />
                </div>
                <div class="eval-page__row">
                  <gl-input label="Night Window Start" type="text" placeholder="HH:mm:ss (optional)" formControlName="nightWindowStart" />
                  <gl-input label="Night Window End" type="text" placeholder="HH:mm:ss (optional)" formControlName="nightWindowEnd" />
                </div>
                <div class="eval-page__row">
                  <label class="master-data-page__field" for="shift-weekend-day1">
                    Weekend Day 1
                    <p-select
                      inputId="shift-weekend-day1"
                      formControlName="weekendDay1"
                      [options]="weekdays"
                      optionLabel="label"
                      optionValue="value"
                      placeholder="— (none)"
                      [showClear]="true"
                      fluid
                    />
                  </label>
                  <label class="master-data-page__field" for="shift-weekend-day2">
                    Weekend Day 2
                    <p-select
                      inputId="shift-weekend-day2"
                      formControlName="weekendDay2"
                      [options]="weekdays"
                      optionLabel="label"
                      optionValue="value"
                      placeholder="— (none)"
                      [showClear]="true"
                      fluid
                    />
                  </label>
                </div>
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingShift()" [disabled]="shiftForm.invalid" (pressed)="createShift()">Add Shift</gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">Shifts</h2>
                <label class="master-data-page__toggle" for="shifts-show-inactive">
                  <p-checkbox
                    inputId="shifts-show-inactive"
                    [binary]="true"
                    [ngModel]="showInactiveShifts()"
                    (onChange)="toggleShowInactiveShifts()"
                  />
                  Show inactive
                </label>
              </div>

              <p-table [value]="shifts()" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>Code</th>
                    <th>Name</th>
                    <th>Facility</th>
                    <th>Hours</th>
                    <th>Status</th>
                    <th class="master-data-page__actions-col">Actions</th>
                  </tr>
                </ng-template>
                <ng-template #body let-s>
                  <tr>
                    <td class="master-data-page__code">{{ s.code }}</td>
                    <td>{{ s.name }}</td>
                    <td>{{ s.facilityName }}</td>
                    <td>{{ s.startTime.substring(0, 5) }}–{{ s.endTime.substring(0, 5) }}</td>
                    <td><p-tag [severity]="s.isActive ? 'success' : 'secondary'" [value]="s.isActive ? 'Active' : 'Inactive'" /></td>
                    <td class="master-data-page__actions-col">
                      <gl-button variant="ghost" (pressed)="toggleShiftActive(s)">
                        {{ s.isActive ? 'Deactivate' : 'Activate' }}
                      </gl-button>
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="6" class="master-data-page__empty">No shifts defined yet.</td></tr>
                </ng-template>
              </p-table>
            </section>
          </div>
        }

        @if (activeTab() === 'assignments') {
          <label class="master-data-page__field" for="shift-assignment-employee">
            Employee
            <p-select
              inputId="shift-assignment-employee"
              [options]="employees()"
              optionLabel="fullName"
              optionValue="id"
              [ngModel]="selectedEmployeeId()"
              (ngModelChange)="onEmployeeChange($event)"
              [ngModelOptions]="{ standalone: true }"
              placeholder="Select an employee..."
              [showClear]="true"
              [filter]="true"
              fluid
            />
          </label>

          @if (selectedEmployeeId()) {
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Assignment History</h2>

              <p-table [value]="assignments()" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>Shift</th>
                    <th>Effective From</th>
                    <th>Effective To</th>
                  </tr>
                </ng-template>
                <ng-template #body let-a>
                  <tr>
                    <td>{{ a.shiftCode }} — {{ a.shiftName }}</td>
                    <td>{{ a.effectiveFrom }}</td>
                    <td>{{ a.effectiveTo ?? '— (ongoing)' }}</td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="3" class="master-data-page__empty">No shift assignments yet.</td></tr>
                </ng-template>
              </p-table>

              <div class="eval-page__row">
                <label class="master-data-page__field" for="shift-assignment-shift">
                  Shift
                  <p-select
                    inputId="shift-assignment-shift"
                    [(ngModel)]="assignShiftIdInput"
                    [ngModelOptions]="{ standalone: true }"
                    [options]="activeShiftOptions()"
                    optionLabel="label"
                    optionValue="value"
                    placeholder="Select shift..."
                    [filter]="true"
                    fluid
                  />
                </label>
                <gl-input label="Effective From" type="date" placeholder="YYYY-MM-DD" [(ngModel)]="assignEffectiveFromInput" [ngModelOptions]="{ standalone: true }" />
              </div>
              <div class="master-data-page__form-actions">
                <gl-button [disabled]="!assignShiftIdInput || !assignEffectiveFromInput" [loading]="assigning()" (pressed)="assignShift()">
                  Assign Shift
                </gl-button>
              </div>
            </section>
          }
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class ShiftsPage {
  private readonly shiftService = inject(ShiftService);
  private readonly facilityService = inject(FacilityService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly types = [...SHIFT_TYPES];
  protected readonly weekdays = [...WEEKDAYS];
  protected readonly activeTab = signal<ShiftsTab>('templates');
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly shifts = signal<Shift[]>([]);
  protected readonly activeShiftOptions = computed(() =>
    this.shifts()
      .filter((s) => s.isActive)
      .map((s) => ({ label: `${s.code} — ${s.name}`, value: s.id })),
  );
  protected readonly assignments = signal<EmployeeShiftAssignment[]>([]);
  protected readonly selectedEmployeeId = signal<string | null>(null);
  protected readonly showInactiveShifts = signal(false);
  protected readonly creatingShift = signal(false);
  protected readonly assigning = signal(false);

  protected assignShiftIdInput: string | null = null;
  protected assignEffectiveFromInput = '';

  protected readonly shiftForm = this.formBuilder.nonNullable.group({
    facilityId: [null as string | null, Validators.required],
    code: ['', Validators.required],
    name: ['', Validators.required],
    type: [1, Validators.required],
    startTime: ['', Validators.required],
    endTime: ['', Validators.required],
    crossesMidnight: [false],
    breakMinutes: [0],
    gracePeriodMinutes: [0],
    minimumHours: [8, Validators.required],
    maximumHours: [8, Validators.required],
    nightWindowStart: [null as string | null],
    nightWindowEnd: [null as string | null],
    weekendDay1: [null as number | null],
    weekendDay2: [null as number | null],
  });

  protected onTabChange(value: string | number | undefined): void {
    if (value !== undefined) {
      this.activeTab.set(value as ShiftsTab);
    }
  }

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadShifts();
  }

  protected toggleShowInactiveShifts(): void {
    this.showInactiveShifts.update((value) => !value);
    this.loadShifts();
  }

  protected createShift(): void {
    if (this.shiftForm.invalid) {
      return;
    }

    const value = this.shiftForm.getRawValue();

    if (!value.facilityId) {
      return;
    }

    this.creatingShift.set(true);

    this.shiftService
      .createShift(
        {
          facilityId: value.facilityId,
          code: value.code,
          name: value.name,
          type: value.type,
          startTime: normalizeTime(value.startTime),
          endTime: normalizeTime(value.endTime),
          crossesMidnight: value.crossesMidnight,
          breakMinutes: value.breakMinutes,
          gracePeriodMinutes: value.gracePeriodMinutes,
          minimumHours: value.minimumHours,
          maximumHours: value.maximumHours,
          nightWindowStart: value.nightWindowStart ? normalizeTime(value.nightWindowStart) : null,
          nightWindowEnd: value.nightWindowEnd ? normalizeTime(value.nightWindowEnd) : null,
          weekendDay1: value.weekendDay1,
          weekendDay2: value.weekendDay2,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success('Shift added.');
          this.creatingShift.set(false);
          this.shiftForm.reset({ type: 1, crossesMidnight: false, breakMinutes: 0, gracePeriodMinutes: 0, minimumHours: 8, maximumHours: 8 });
          this.loadShifts();
        },
        error: () => {
          this.toastService.error('Failed to add shift.');
          this.creatingShift.set(false);
        },
      });
  }

  protected toggleShiftActive(shift: Shift): void {
    const nextActive = !shift.isActive;

    this.shiftService.setShiftActive(shift.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Shift activated.' : 'Shift deactivated.');
        this.loadShifts();
      },
      error: () => this.toastService.error('Failed to update shift status.'),
    });
  }

  protected onEmployeeChange(employeeId: string | null | undefined): void {
    employeeId = employeeId ?? null;
    this.selectedEmployeeId.set(employeeId);
    this.assignShiftIdInput = null;
    this.assignEffectiveFromInput = '';

    if (employeeId) {
      this.loadAssignments(employeeId);
    } else {
      this.assignments.set([]);
    }
  }

  protected assignShift(): void {
    const employeeId = this.selectedEmployeeId();

    if (!employeeId || !this.assignShiftIdInput || !this.assignEffectiveFromInput) {
      return;
    }

    this.assigning.set(true);

    this.shiftService
      .assignEmployeeShift(
        { employeeId, shiftId: this.assignShiftIdInput, effectiveFrom: this.assignEffectiveFromInput },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success('Shift assigned.');
          this.assigning.set(false);
          this.assignShiftIdInput = null;
          this.assignEffectiveFromInput = '';
          this.loadAssignments(employeeId);
        },
        error: () => {
          this.toastService.error('Failed to assign shift.');
          this.assigning.set(false);
        },
      });
  }

  private loadShifts(): void {
    this.shiftService.listShifts(null, this.showInactiveShifts()).subscribe((shifts) => this.shifts.set([...shifts]));
  }

  private loadAssignments(employeeId: string): void {
    this.shiftService.listEmployeeShiftAssignments(employeeId).subscribe((assignments) => this.assignments.set([...assignments]));
  }
}

function normalizeTime(value: string): string {
  return value.length === 5 ? `${value}:00` : value;
}
