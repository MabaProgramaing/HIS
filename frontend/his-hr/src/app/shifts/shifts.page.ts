import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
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
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Shift Management</h1>

        <div class="master-data-page__tabs" role="tablist">
          <button type="button" role="tab" class="master-data-page__tab" [class.master-data-page__tab--active]="activeTab() === 'templates'" (click)="activeTab.set('templates')">
            Shift Templates
          </button>
          <button type="button" role="tab" class="master-data-page__tab" [class.master-data-page__tab--active]="activeTab() === 'assignments'" (click)="activeTab.set('assignments')">
            Employee Assignments
          </button>
        </div>

        @if (activeTab() === 'templates') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">New Shift</h2>

              <form [formGroup]="shiftForm" (ngSubmit)="createShift()" class="master-data-page__form">
                <label class="master-data-page__field">
                  Facility <span aria-hidden="true">*</span>
                  <select class="master-data-page__select" formControlName="facilityId">
                    <option [ngValue]="null">Select facility...</option>
                    @for (f of facilities(); track f.id) {
                      <option [ngValue]="f.id">{{ f.name }}</option>
                    }
                  </select>
                </label>
                <gl-input label="Code" formControlName="code" [required]="true" placeholder="e.g. DAY-8" />
                <gl-input label="Name" formControlName="name" [required]="true" placeholder="e.g. Day Shift" />
                <label class="master-data-page__field">
                  Type <span aria-hidden="true">*</span>
                  <select class="master-data-page__select" formControlName="type">
                    @for (t of types; track t.value) {
                      <option [ngValue]="t.value">{{ t.label }}</option>
                    }
                  </select>
                </label>
                <div class="eval-page__row">
                  <gl-input label="Start Time" type="text" placeholder="HH:mm:ss" formControlName="startTime" [required]="true" />
                  <gl-input label="End Time" type="text" placeholder="HH:mm:ss" formControlName="endTime" [required]="true" />
                </div>
                <label class="master-data-page__field">
                  <input type="checkbox" formControlName="crossesMidnight" />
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
                  <label class="master-data-page__field">
                    Weekend Day 1
                    <select class="master-data-page__select" formControlName="weekendDay1">
                      <option [ngValue]="null">— (none)</option>
                      @for (d of weekdays; track d.value) {
                        <option [ngValue]="d.value">{{ d.label }}</option>
                      }
                    </select>
                  </label>
                  <label class="master-data-page__field">
                    Weekend Day 2
                    <select class="master-data-page__select" formControlName="weekendDay2">
                      <option [ngValue]="null">— (none)</option>
                      @for (d of weekdays; track d.value) {
                        <option [ngValue]="d.value">{{ d.label }}</option>
                      }
                    </select>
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
                <label class="master-data-page__toggle">
                  <input type="checkbox" [checked]="showInactiveShifts()" (change)="toggleShowInactiveShifts()" />
                  Show inactive
                </label>
              </div>

              @if (shifts().length === 0) {
                <p class="master-data-page__empty">No shifts defined yet.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>Code</th>
                        <th>Name</th>
                        <th>Facility</th>
                        <th>Hours</th>
                        <th>Status</th>
                        <th class="master-data-page__actions-col">Actions</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (s of shifts(); track s.id) {
                        <tr>
                          <td class="master-data-page__code">{{ s.code }}</td>
                          <td>{{ s.name }}</td>
                          <td>{{ s.facilityName }}</td>
                          <td>{{ s.startTime.substring(0, 5) }}–{{ s.endTime.substring(0, 5) }}</td>
                          <td>{{ s.isActive ? 'Active' : 'Inactive' }}</td>
                          <td class="master-data-page__actions-col">
                            <gl-button variant="ghost" (pressed)="toggleShiftActive(s)">
                              {{ s.isActive ? 'Deactivate' : 'Activate' }}
                            </gl-button>
                          </td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>
          </div>
        }

        @if (activeTab() === 'assignments') {
          <label class="master-data-page__field">
            Employee
            <select class="master-data-page__select" [ngModel]="selectedEmployeeId()" (ngModelChange)="onEmployeeChange($event)" [ngModelOptions]="{ standalone: true }">
              <option [ngValue]="null">Select an employee...</option>
              @for (e of employees(); track e.id) {
                <option [ngValue]="e.id">{{ e.fullName }}</option>
              }
            </select>
          </label>

          @if (selectedEmployeeId()) {
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Assignment History</h2>

              @if (assignments().length === 0) {
                <p class="master-data-page__empty">No shift assignments yet.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>Shift</th>
                        <th>Effective From</th>
                        <th>Effective To</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (a of assignments(); track a.id) {
                        <tr>
                          <td>{{ a.shiftCode }} — {{ a.shiftName }}</td>
                          <td>{{ a.effectiveFrom }}</td>
                          <td>{{ a.effectiveTo ?? '— (ongoing)' }}</td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }

              <div class="eval-page__row">
                <label class="master-data-page__field">
                  Shift
                  <select class="master-data-page__select" [(ngModel)]="assignShiftIdInput" [ngModelOptions]="{ standalone: true }">
                    <option [ngValue]="null">Select shift...</option>
                    @for (s of activeShifts(); track s.id) {
                      <option [ngValue]="s.id">{{ s.code }} — {{ s.name }}</option>
                    }
                  </select>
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

  protected readonly types = SHIFT_TYPES;
  protected readonly weekdays = WEEKDAYS;
  protected readonly activeTab = signal<ShiftsTab>('templates');
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly shifts = signal<Shift[]>([]);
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

  protected get activeShifts(): () => Shift[] {
    return () => this.shifts().filter((s) => s.isActive);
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

  protected onEmployeeChange(employeeId: string | null): void {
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
