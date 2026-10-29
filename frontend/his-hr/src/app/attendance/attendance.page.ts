import { formatDate } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  InputComponent, ToastService, localDateKey, type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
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

// Hours:minutes rather than a bare minute count -- "655m" makes a reader do the division, and a zero
// reads as the letter o in this font. Nothing late / no overtime shows as a dash like any empty cell.
function hoursMinutes(minutes: number): string {
  if (!minutes) return '—';
  return `${Math.floor(minutes / 60)}:${String(minutes % 60).padStart(2, '0')}`;
}

// Punches are stored in UTC; shown in the viewer's local time, as ESS shows the same records.
function localTime(instant: string | null): string {
  return instant ? formatDate(instant, 'HH:mm', 'en') : '—';
}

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
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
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

        @if (activeTab() === 'records') {
          <gl-data-table
            [items]="records()"
            [columns]="recordsColumns()"
            [lazy]="false"
            [showFiltersButton]="true"
            [activeFilterSummary]="recordsFilterSummary()"
            (clearFilters)="clearRecordsFilters()"
          >
            @if (employeeIdFilter()) {
              <gl-button toolbar-actions variant="secondary" [loading]="recalculating()" (pressed)="recalculate()">
                {{ 'attendance.records.recalculate' | translate }}
              </gl-button>
            }
            <ng-template glFilters>
              <label class="master-data-page__field" for="attendance-employee-filter">
                {{ 'attendance.employee' | translate }}
                <p-select
                  inputId="attendance-employee-filter"
                  [ngModel]="employeeIdFilter()"
                  (ngModelChange)="employeeIdFilter.set($event)"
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
              <gl-input
                [label]="'attendance.from' | translate"
                type="date"
                placeholder="YYYY-MM-DD"
                [ngModel]="dateFromFilter()"
                (ngModelChange)="dateFromFilter.set($event)"
                [ngModelOptions]="{ standalone: true }"
              />
              <gl-input
                [label]="'attendance.to' | translate"
                type="date"
                placeholder="YYYY-MM-DD"
                [ngModel]="dateToFilter()"
                (ngModelChange)="dateToFilter.set($event)"
                [ngModelOptions]="{ standalone: true }"
              />
              <label class="master-data-page__toggle" for="attendance-exceptions-only">
                <p-checkbox
                  inputId="attendance-exceptions-only"
                  [binary]="true"
                  [ngModel]="exceptionsOnlyFilter()"
                  (ngModelChange)="exceptionsOnlyFilter.set($event)"
                  [ngModelOptions]="{ standalone: true }"
                />
                {{ 'attendance.records.exceptionsOnly' | translate }}
              </label>
              <gl-button (pressed)="loadRecords()">{{ 'attendance.applyFilter' | translate }}</gl-button>
            </ng-template>
            <ng-template glCell="flags" let-r>
              @if (r.isAbsent) { <span class="eval-page__status-badge">{{ 'attendance.records.flagAbsent' | translate }}</span> }
              @if (r.hasMissingPunch) { <span class="eval-page__status-badge">{{ 'attendance.records.flagMissingPunch' | translate }}</span> }
              @if (r.isWeekend) { <span class="eval-page__status-badge">{{ 'attendance.records.flagWeekend' | translate }}</span> }
              @if (r.isHoliday) { <span class="eval-page__status-badge">{{ 'attendance.records.flagHoliday' | translate }}</span> }
            </ng-template>
          </gl-data-table>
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

          <gl-data-table
            [items]="rawTransactions()"
            [columns]="rawColumns()"
            [lazy]="false"
            [showFiltersButton]="true"
            [activeFilterSummary]="rawFilterSummary()"
            (clearFilters)="clearRawFilters()"
          >
            <ng-template glFilters>
              <label class="master-data-page__field" for="attendance-employee-filter-raw">
                {{ 'attendance.employee' | translate }}
                <p-select
                  inputId="attendance-employee-filter-raw"
                  [ngModel]="employeeIdFilter()"
                  (ngModelChange)="employeeIdFilter.set($event)"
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
              <gl-input
                [label]="'attendance.from' | translate"
                type="date"
                placeholder="YYYY-MM-DD"
                [ngModel]="dateFromFilter()"
                (ngModelChange)="dateFromFilter.set($event)"
                [ngModelOptions]="{ standalone: true }"
              />
              <gl-input
                [label]="'attendance.to' | translate"
                type="date"
                placeholder="YYYY-MM-DD"
                [ngModel]="dateToFilter()"
                (ngModelChange)="dateToFilter.set($event)"
                [ngModelOptions]="{ standalone: true }"
              />
              <gl-button (pressed)="loadRawTransactions()">{{ 'attendance.applyFilter' | translate }}</gl-button>
            </ng-template>
          </gl-data-table>
        }

        @if (activeTab() === 'backlog') {
          <gl-data-table
            [items]="backlog()"
            [columns]="backlogColumns()"
            [lazy]="false"
            [rowKey]="'employeeId'"
            [title]="'attendance.backlog.title' | translate"
            [description]="'attendance.backlog.description' | translate"
            [rowActions]="backlogRowActions()"
          >
            <gl-button toolbar-actions variant="secondary" (pressed)="loadBacklog()">{{ 'attendance.applyFilter' | translate }}</gl-button>
          </gl-data-table>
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

  // Signals, not plain fields -- `recordsFilterSummary`/`rawFilterSummary` below are computed() from
  // these, and a computed() does not register a plain field read as a tracked dependency.
  protected readonly employeeIdFilter = signal<string | null>(null);
  protected readonly dateFromFilter = signal('');
  protected readonly dateToFilter = signal('');
  protected readonly exceptionsOnlyFilter = signal(false);

  protected punchEmployeeIdInput: string | null = null;
  protected punchTypeInput = 1;
  protected punchTimestampInput = '';
  protected punchSourceInput = 8;

  constructor() {
    const today = new Date();
    const thirtyDaysAgo = new Date(today);
    thirtyDaysAgo.setDate(today.getDate() - 30);

    this.dateFromFilter.set(localDateKey(thirtyDaysAgo));
    this.dateToFilter.set(localDateKey(today));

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

  protected readonly recordsColumns = computed<DataTableColumn<AttendanceRecord>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'employee', header: this.translate.instant('attendance.employee'), alwaysVisible: true, cell: (row) => row.employeeName },
      { key: 'date', header: this.translate.instant('attendance.records.columnDate'), cell: (row) => row.attendanceDate },
      { key: 'shift', header: this.translate.instant('attendance.records.columnShift'), cell: (row) => row.shiftName ?? '—' },
      { key: 'checkIn', header: this.translate.instant('attendance.records.columnCheckIn'), cell: (row) => localTime(row.checkInAt) },
      { key: 'checkOut', header: this.translate.instant('attendance.records.columnCheckOut'), cell: (row) => localTime(row.checkOutAt) },
      { key: 'working', header: this.translate.instant('attendance.records.columnWorking'), cell: (row) => hoursMinutes(row.workingMinutes) },
      { key: 'late', header: this.translate.instant('attendance.records.columnLate'), cell: (row) => hoursMinutes(row.lateMinutes) },
      { key: 'overtime', header: this.translate.instant('attendance.records.columnOvertime'), cell: (row) => hoursMinutes(row.overtimeMinutes) },
      { key: 'flags', header: this.translate.instant('attendance.records.columnFlags'), exportable: false },
    ];
  });

  protected readonly recordsFilterSummary = computed(() => {
    const summary: string[] = [];
    const employee = this.employees().find((e) => e.id === this.employeeIdFilter());
    if (employee) summary.push(employee.fullName);
    if (this.exceptionsOnlyFilter()) summary.push(this.translate.instant('attendance.records.exceptionsOnly'));
    return summary;
  });

  protected clearRecordsFilters(): void {
    this.employeeIdFilter.set(null);
    this.exceptionsOnlyFilter.set(false);
    this.loadRecords();
  }

  protected readonly rawColumns = computed<DataTableColumn<RawAttendanceTransaction>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'employee', header: this.translate.instant('attendance.employee'), alwaysVisible: true, cell: (row) => row.employeeName },
      { key: 'timestamp', header: this.translate.instant('attendance.raw.columnTimestamp'), cell: (row) => row.punchTimestamp },
      { key: 'type', header: this.translate.instant('attendance.raw.columnType'), cell: (row) => this.punchTypeLabel(row.punchType) },
      { key: 'source', header: this.translate.instant('attendance.source'), cell: (row) => this.sourceLabel(row.source) },
      { key: 'device', header: this.translate.instant('attendance.raw.columnDevice'), cell: (row) => row.deviceName ?? '—' },
      { key: 'location', header: this.translate.instant('attendance.raw.columnLocation'), cell: (row) => row.location ?? '—' },
    ];
  });

  protected readonly rawFilterSummary = computed(() => {
    const employee = this.employees().find((e) => e.id === this.employeeIdFilter());
    return employee ? [employee.fullName] : [];
  });

  protected clearRawFilters(): void {
    this.employeeIdFilter.set(null);
    this.loadRawTransactions();
  }

  protected readonly backlogColumns = computed<DataTableColumn<AttendanceRecalculationBacklogItem>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'employee', header: this.translate.instant('attendance.employee'), alwaysVisible: true, cell: (row) => row.employeeName },
      { key: 'date', header: this.translate.instant('attendance.backlog.columnDate'), cell: (row) => row.attendanceDate },
      { key: 'detectedAt', header: this.translate.instant('attendance.backlog.columnDetectedAt'), cell: (row) => formatDate(row.detectedAt, 'yyyy-MM-dd HH:mm', 'en') },
    ];
  });

  protected readonly backlogRowActions = computed<DataTableRowAction<AttendanceRecalculationBacklogItem>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-plus',
        label: this.translate.instant('attendance.backlog.createAdjustment'),
        onClick: (row) => this.createAdjustmentFor(row),
      },
    ];
  });

  protected loadRecords(): void {
    this.attendanceService
      .listRecords(this.employeeIdFilter(), this.dateFromFilter(), this.dateToFilter(), this.exceptionsOnlyFilter())
      .subscribe({
        next: (records) => this.records.set([...records]),
        error: () => this.toastService.error(this.translate.instant('attendance.toast.loadRecordsFailed')),
      });
  }

  protected loadRawTransactions(): void {
    this.attendanceService.listRawTransactions(this.employeeIdFilter(), null, this.dateFromFilter(), this.dateToFilter()).subscribe({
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
    const employeeId = this.employeeIdFilter();

    if (!employeeId) {
      return;
    }

    this.recalculating.set(true);

    this.attendanceService.recalculate(employeeId, this.dateFromFilter(), this.dateToFilter()).subscribe({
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
