import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TabsModule } from 'primeng/tabs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import {
  ATTENDANCE_SOURCES,
  AttendanceRecalculationBacklogItem,
  AttendanceRecord,
  MANUAL_ATTENDANCE_SOURCES,
  PUNCH_TYPES,
  RawAttendanceTransaction,
} from './attendance.models';
import { AttendanceService } from './attendance.service';

type AttendanceTab = 'records' | 'raw' | 'backlog';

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
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'attendance.title' | translate }}</h1>

        <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)" class="master-data-page__tabs">
          <p-tablist>
            <p-tab value="records">{{ 'attendance.tabs.records' | translate }}</p-tab>
            <p-tab value="raw">{{ 'attendance.tabs.raw' | translate }}</p-tab>
            <p-tab value="backlog">{{ 'attendance.tabs.backlog' | translate }}</p-tab>
          </p-tablist>
        </p-tabs>

        @if (activeTab() !== 'backlog') {
          <div class="eval-page__row">
            <label class="master-data-page__field" for="attendance-employee-filter">
              {{ 'attendance.employee' | translate }}
              <p-select
                inputId="attendance-employee-filter"
                [(ngModel)]="employeeIdFilter"
                [ngModelOptions]="{ standalone: true }"
                [options]="employees()"
                optionLabel="fullName"
                optionValue="id"
                [placeholder]="'attendance.allEmployees' | translate"
                [showClear]="true"
                [filter]="true"
                fluid
              />
            </label>
            <gl-input [label]="'attendance.from' | translate" type="date" placeholder="YYYY-MM-DD" [(ngModel)]="dateFromFilter" [ngModelOptions]="{ standalone: true }" />
            <gl-input [label]="'attendance.to' | translate" type="date" placeholder="YYYY-MM-DD" [(ngModel)]="dateToFilter" [ngModelOptions]="{ standalone: true }" />
          </div>
        }

        @if (activeTab() === 'records') {
          <div class="eval-page__actions">
            <label class="master-data-page__toggle" for="attendance-exceptions-only">
              <p-checkbox
                inputId="attendance-exceptions-only"
                [binary]="true"
                [(ngModel)]="exceptionsOnlyFilter"
                [ngModelOptions]="{ standalone: true }"
              />
              {{ 'attendance.records.exceptionsOnly' | translate }}
            </label>
            <gl-button (pressed)="loadRecords()">{{ 'attendance.applyFilter' | translate }}</gl-button>
            @if (employeeIdFilter) {
              <gl-button variant="secondary" [loading]="recalculating()" (pressed)="recalculate()">{{ 'attendance.records.recalculate' | translate }}</gl-button>
            }
          </div>

          <section class="master-data-page__card">
            <p-table [value]="records()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>{{ 'attendance.employee' | translate }}</th>
                  <th>{{ 'attendance.records.columnDate' | translate }}</th>
                  <th>{{ 'attendance.records.columnShift' | translate }}</th>
                  <th>{{ 'attendance.records.columnCheckIn' | translate }}</th>
                  <th>{{ 'attendance.records.columnCheckOut' | translate }}</th>
                  <th>{{ 'attendance.records.columnWorking' | translate }}</th>
                  <th>{{ 'attendance.records.columnLate' | translate }}</th>
                  <th>{{ 'attendance.records.columnOvertime' | translate }}</th>
                  <th>{{ 'attendance.records.columnFlags' | translate }}</th>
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
                    @if (r.isAbsent) { <span class="eval-page__status-badge">{{ 'attendance.records.flagAbsent' | translate }}</span> }
                    @if (r.hasMissingPunch) { <span class="eval-page__status-badge">{{ 'attendance.records.flagMissingPunch' | translate }}</span> }
                    @if (r.isWeekend) { <span class="eval-page__status-badge">{{ 'attendance.records.flagWeekend' | translate }}</span> }
                    @if (r.isHoliday) { <span class="eval-page__status-badge">{{ 'attendance.records.flagHoliday' | translate }}</span> }
                  </td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="9" class="master-data-page__empty">{{ 'attendance.records.empty' | translate }}</td></tr>
              </ng-template>
            </p-table>
          </section>
        }

        @if (activeTab() === 'raw') {
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'attendance.raw.recordPunchTitle' | translate }}</h2>
            <div class="eval-page__row">
              <label class="master-data-page__field" for="punch-employee">
                {{ 'attendance.employee' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="punch-employee"
                  [(ngModel)]="punchEmployeeIdInput"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  [placeholder]="'attendance.raw.selectEmployee' | translate"
                  [filter]="true"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="punch-type">
                {{ 'attendance.raw.punchTypeLabel' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="punch-type"
                  [(ngModel)]="punchTypeInput"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="punchTypes()"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>
            </div>
            <div class="eval-page__row">
              <gl-input [label]="'attendance.raw.punchTimestamp' | translate" type="text" placeholder="YYYY-MM-DDTHH:mm:ssZ" [(ngModel)]="punchTimestampInput" [ngModelOptions]="{ standalone: true }" />
              <label class="master-data-page__field" for="punch-source">
                {{ 'attendance.source' | translate }}
                <p-select
                  inputId="punch-source"
                  [(ngModel)]="punchSourceInput"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="sources()"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>
            </div>
            <div class="master-data-page__form-actions">
              <gl-button [loading]="recordingPunch()" [disabled]="!punchEmployeeIdInput || !punchTimestampInput" (pressed)="recordManualPunch()">
                {{ 'attendance.raw.recordButton' | translate }}
              </gl-button>
            </div>
          </section>

          <div class="master-data-page__form-actions">
            <gl-button (pressed)="loadRawTransactions()">{{ 'attendance.applyFilter' | translate }}</gl-button>
          </div>

          <section class="master-data-page__card">
            <p-table [value]="rawTransactions()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>{{ 'attendance.employee' | translate }}</th>
                  <th>{{ 'attendance.raw.columnTimestamp' | translate }}</th>
                  <th>{{ 'attendance.raw.columnType' | translate }}</th>
                  <th>{{ 'attendance.source' | translate }}</th>
                  <th>{{ 'attendance.raw.columnDevice' | translate }}</th>
                  <th>{{ 'attendance.raw.columnLocation' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-t>
                <tr>
                  <td>{{ t.employeeName }}</td>
                  <td>{{ t.punchTimestamp }}</td>
                  <td>{{ punchTypeLabel(t.punchType) }}</td>
                  <td>{{ sourceLabel(t.source) }}</td>
                  <td>{{ t.deviceName ?? '—' }}</td>
                  <td>{{ t.location ?? '—' }}</td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="6" class="master-data-page__empty">{{ 'attendance.raw.empty' | translate }}</td></tr>
              </ng-template>
            </p-table>
          </section>
        }

        @if (activeTab() === 'backlog') {
          <section class="master-data-page__card">
            <div class="master-data-page__card-header">
              <h2 class="master-data-page__card-title">{{ 'attendance.backlog.title' | translate }}</h2>
              <gl-button variant="secondary" (pressed)="loadBacklog()">{{ 'attendance.applyFilter' | translate }}</gl-button>
            </div>
            <p>{{ 'attendance.backlog.description' | translate }}</p>
            <p-table [value]="backlog()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>{{ 'attendance.employee' | translate }}</th>
                  <th>{{ 'attendance.backlog.columnDate' | translate }}</th>
                  <th>{{ 'attendance.backlog.columnDetectedAt' | translate }}</th>
                  <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-b>
                <tr>
                  <td>{{ b.employeeName }}</td>
                  <td>{{ b.attendanceDate }}</td>
                  <td>{{ b.detectedAt.substring(0, 16) }}</td>
                  <td class="master-data-page__actions-col">
                    <gl-button variant="ghost" (pressed)="createAdjustmentFor(b)">{{ 'attendance.backlog.createAdjustment' | translate }}</gl-button>
                  </td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="4" class="master-data-page__empty">{{ 'attendance.backlog.empty' | translate }}</td></tr>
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
  private readonly translate = inject(TranslateService);
  private readonly router = inject(Router);

  protected readonly punchTypes = computed(() => {
    this.translate.currentLang();
    return PUNCH_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`attendance.punchTypes.${t.translationKey}`) }));
  });
  protected readonly sources = computed(() => {
    this.translate.currentLang();
    return MANUAL_ATTENDANCE_SOURCES.map((s) => ({ value: s.value, label: this.translate.instant(`attendance.sources.${s.translationKey}`) }));
  });
  protected readonly activeTab = signal<AttendanceTab>('records');
  protected readonly employees = signal<Employee[]>([]);
  protected readonly records = signal<AttendanceRecord[]>([]);
  protected readonly rawTransactions = signal<RawAttendanceTransaction[]>([]);
  protected readonly backlog = signal<AttendanceRecalculationBacklogItem[]>([]);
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
    if (value === undefined) {
      return;
    }

    this.activeTab.set(value as AttendanceTab);

    if (value === 'backlog' && this.backlog().length === 0) {
      this.loadBacklog();
    }
  }

  protected punchTypeLabel(name: string): string {
    const type = PUNCH_TYPES.find((t) => t.name === name);
    return type ? this.translate.instant(`attendance.punchTypes.${type.translationKey}`) : name;
  }

  protected sourceLabel(name: string): string {
    const source = ATTENDANCE_SOURCES.find((s) => s.name === name);
    return source ? this.translate.instant(`attendance.sources.${source.translationKey}`) : name;
  }

  protected loadRecords(): void {
    this.attendanceService.listRecords(this.employeeIdFilter, this.dateFromFilter, this.dateToFilter, this.exceptionsOnlyFilter).subscribe({
      next: (records) => this.records.set([...records]),
      error: () => this.toastService.error(this.translate.instant('attendance.toast.loadRecordsFailed')),
    });
  }

  protected loadRawTransactions(): void {
    this.attendanceService.listRawTransactions(this.employeeIdFilter, null, this.dateFromFilter, this.dateToFilter).subscribe({
      next: (transactions) => this.rawTransactions.set([...transactions]),
      error: () => this.toastService.error(this.translate.instant('attendance.toast.loadRawFailed')),
    });
  }

  protected loadBacklog(): void {
    this.attendanceService.getRecalculationBacklog().subscribe({
      next: (items) => this.backlog.set([...items]),
      error: () => this.toastService.error(this.translate.instant('attendance.toast.loadBacklogFailed')),
    });
  }

  protected createAdjustmentFor(item: AttendanceRecalculationBacklogItem): void {
    this.router.navigate(['/attendance-adjustments'], { queryParams: { employeeId: item.employeeId, attendanceDate: item.attendanceDate } });
  }

  protected recalculate(): void {
    if (!this.employeeIdFilter) {
      return;
    }

    this.recalculating.set(true);

    this.attendanceService.recalculate(this.employeeIdFilter, this.dateFromFilter, this.dateToFilter).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('attendance.toast.recalculated'));
        this.recalculating.set(false);
        this.loadRecords();
      },
      error: () => {
        this.toastService.error(this.translate.instant('attendance.toast.recalculateFailed'));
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
          this.toastService.success(this.translate.instant('attendance.toast.punchRecorded'));
          this.recordingPunch.set(false);
          this.punchTimestampInput = '';
          this.loadRawTransactions();
          this.loadRecords();
        },
        error: () => {
          this.toastService.error(this.translate.instant('attendance.toast.recordPunchFailed'));
          this.recordingPunch.set(false);
        },
      });
  }
}
