import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TabsModule } from 'primeng/tabs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { AttendanceRecord, MANUAL_ATTENDANCE_SOURCES, PUNCH_TYPES, RawAttendanceTransaction } from './attendance.models';
import { AttendanceService } from './attendance.service';

type AttendanceTab = 'records' | 'raw';

@Component({
  selector: 'his-hr-attendance-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    FormsModule,
    CheckboxModule,
    SelectModule,
    TableModule,
    TabsModule,
    HrNavComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Attendance</h1>

        <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)" class="master-data-page__tabs">
          <p-tablist>
            <p-tab value="records">Attendance Records</p-tab>
            <p-tab value="raw">Raw Punches</p-tab>
          </p-tablist>
        </p-tabs>

        <div class="eval-page__row">
          <label class="master-data-page__field" for="attendance-employee-filter">
            Employee
            <p-select
              inputId="attendance-employee-filter"
              [(ngModel)]="employeeIdFilter"
              [ngModelOptions]="{ standalone: true }"
              [options]="employees()"
              optionLabel="fullName"
              optionValue="id"
              placeholder="All employees"
              [showClear]="true"
              [filter]="true"
              fluid
            />
          </label>
          <gl-input label="From" type="date" placeholder="YYYY-MM-DD" [(ngModel)]="dateFromFilter" [ngModelOptions]="{ standalone: true }" />
          <gl-input label="To" type="date" placeholder="YYYY-MM-DD" [(ngModel)]="dateToFilter" [ngModelOptions]="{ standalone: true }" />
        </div>

        @if (activeTab() === 'records') {
          <div class="eval-page__actions">
            <label class="master-data-page__toggle" for="attendance-exceptions-only">
              <p-checkbox
                inputId="attendance-exceptions-only"
                [binary]="true"
                [(ngModel)]="exceptionsOnlyFilter"
                [ngModelOptions]="{ standalone: true }"
              />
              Exceptions only
            </label>
            <gl-button (pressed)="loadRecords()">Apply Filter</gl-button>
            @if (employeeIdFilter) {
              <gl-button variant="secondary" [loading]="recalculating()" (pressed)="recalculate()">Recalculate</gl-button>
            }
          </div>

          <section class="master-data-page__card">
            <p-table [value]="records()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>Employee</th>
                  <th>Date</th>
                  <th>Shift</th>
                  <th>Check In</th>
                  <th>Check Out</th>
                  <th>Working</th>
                  <th>Late</th>
                  <th>Overtime</th>
                  <th>Flags</th>
                </tr>
              </ng-template>
              <ng-template #body let-r>
                <tr>
                  <td>{{ r.employeeName }}</td>
                  <td>{{ r.attendanceDate }}</td>
                  <td>{{ r.shiftName ?? '—' }}</td>
                  <td>{{ r.checkInAt ? r.checkInAt.substring(11, 16) : '—' }}</td>
                  <td>{{ r.checkOutAt ? r.checkOutAt.substring(11, 16) : '—' }}</td>
                  <td>{{ r.workingMinutes }}m</td>
                  <td>{{ r.lateMinutes }}m</td>
                  <td>{{ r.overtimeMinutes }}m</td>
                  <td>
                    @if (r.isAbsent) { <span class="eval-page__status-badge">Absent</span> }
                    @if (r.hasMissingPunch) { <span class="eval-page__status-badge">Missing Punch</span> }
                    @if (r.isWeekend) { <span class="eval-page__status-badge">Weekend</span> }
                    @if (r.isHoliday) { <span class="eval-page__status-badge">Holiday</span> }
                  </td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="9" class="master-data-page__empty">No attendance records for this range.</td></tr>
              </ng-template>
            </p-table>
          </section>
        }

        @if (activeTab() === 'raw') {
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Record Manual Punch</h2>
            <div class="eval-page__row">
              <label class="master-data-page__field" for="punch-employee">
                Employee <span aria-hidden="true">*</span>
                <p-select
                  inputId="punch-employee"
                  [(ngModel)]="punchEmployeeIdInput"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  placeholder="Select employee..."
                  [filter]="true"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="punch-type">
                Punch Type <span aria-hidden="true">*</span>
                <p-select
                  inputId="punch-type"
                  [(ngModel)]="punchTypeInput"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="punchTypes"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>
            </div>
            <div class="eval-page__row">
              <gl-input label="Punch Timestamp (UTC)" type="text" placeholder="YYYY-MM-DDTHH:mm:ssZ" [(ngModel)]="punchTimestampInput" [ngModelOptions]="{ standalone: true }" />
              <label class="master-data-page__field" for="punch-source">
                Source
                <p-select
                  inputId="punch-source"
                  [(ngModel)]="punchSourceInput"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="sources"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>
            </div>
            <div class="master-data-page__form-actions">
              <gl-button [loading]="recordingPunch()" [disabled]="!punchEmployeeIdInput || !punchTimestampInput" (pressed)="recordManualPunch()">
                Record Punch
              </gl-button>
            </div>
          </section>

          <div class="master-data-page__form-actions">
            <gl-button (pressed)="loadRawTransactions()">Apply Filter</gl-button>
          </div>

          <section class="master-data-page__card">
            <p-table [value]="rawTransactions()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>Employee</th>
                  <th>Timestamp (UTC)</th>
                  <th>Type</th>
                  <th>Source</th>
                  <th>Device</th>
                  <th>Location</th>
                </tr>
              </ng-template>
              <ng-template #body let-t>
                <tr>
                  <td>{{ t.employeeName }}</td>
                  <td>{{ t.punchTimestamp }}</td>
                  <td>{{ t.punchType }}</td>
                  <td>{{ t.source }}</td>
                  <td>{{ t.deviceName ?? '—' }}</td>
                  <td>{{ t.location ?? '—' }}</td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="6" class="master-data-page__empty">No raw punches for this range.</td></tr>
              </ng-template>
            </p-table>
          </section>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../oppe/oppe.page.scss',
})
export class AttendancePage {
  private readonly attendanceService = inject(AttendanceService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);

  protected readonly punchTypes = [...PUNCH_TYPES];
  protected readonly sources = [...MANUAL_ATTENDANCE_SOURCES];
  protected readonly activeTab = signal<AttendanceTab>('records');
  protected readonly employees = signal<Employee[]>([]);
  protected readonly records = signal<AttendanceRecord[]>([]);
  protected readonly rawTransactions = signal<RawAttendanceTransaction[]>([]);
  protected readonly recalculating = signal(false);
  protected readonly recordingPunch = signal(false);

  protected employeeIdFilter: string | null = null;
  protected dateFromFilter: string;
  protected dateToFilter: string;
  protected exceptionsOnlyFilter = false;

  protected punchEmployeeIdInput: string | null = null;
  protected punchTypeInput = 1;
  protected punchTimestampInput = '';
  protected punchSourceInput = 8;

  constructor() {
    const today = new Date();
    const thirtyDaysAgo = new Date(today);
    thirtyDaysAgo.setDate(today.getDate() - 30);

    this.dateFromFilter = thirtyDaysAgo.toISOString().substring(0, 10);
    this.dateToFilter = today.toISOString().substring(0, 10);

    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadRecords();
  }

  protected onTabChange(value: string | number | undefined): void {
    if (value !== undefined) {
      this.activeTab.set(value as AttendanceTab);
    }
  }

  protected loadRecords(): void {
    this.attendanceService.listRecords(this.employeeIdFilter, this.dateFromFilter, this.dateToFilter, this.exceptionsOnlyFilter).subscribe({
      next: (records) => this.records.set([...records]),
      error: () => this.toastService.error('Failed to load attendance records.'),
    });
  }

  protected loadRawTransactions(): void {
    this.attendanceService.listRawTransactions(this.employeeIdFilter, null, this.dateFromFilter, this.dateToFilter).subscribe({
      next: (transactions) => this.rawTransactions.set([...transactions]),
      error: () => this.toastService.error('Failed to load raw punches.'),
    });
  }

  protected recalculate(): void {
    if (!this.employeeIdFilter) {
      return;
    }

    this.recalculating.set(true);

    this.attendanceService.recalculate(this.employeeIdFilter, this.dateFromFilter, this.dateToFilter).subscribe({
      next: () => {
        this.toastService.success('Attendance recalculated.');
        this.recalculating.set(false);
        this.loadRecords();
      },
      error: () => {
        this.toastService.error('Failed to recalculate attendance.');
        this.recalculating.set(false);
      },
    });
  }

  protected recordManualPunch(): void {
    if (!this.punchEmployeeIdInput || !this.punchTimestampInput) {
      return;
    }

    this.recordingPunch.set(true);

    this.attendanceService
      .recordManualPunch(
        {
          employeeId: this.punchEmployeeIdInput,
          punchTimestamp: this.punchTimestampInput,
          punchType: this.punchTypeInput,
          source: this.punchSourceInput,
          location: null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success('Punch recorded.');
          this.recordingPunch.set(false);
          this.punchTimestampInput = '';
          this.loadRawTransactions();
          this.loadRecords();
        },
        error: () => {
          this.toastService.error('Failed to record punch.');
          this.recordingPunch.set(false);
        },
      });
  }
}
