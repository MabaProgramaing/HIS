import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { TrainingCourse } from '../training/training.models';
import { TrainingCourseService } from '../training/training.service';
import { ReportResultDto, TRAINING_REPORT_TYPES } from './report.models';
import { ReportsService } from './reports.service';
import { ReportViewerComponent } from './report-viewer.component';

const PAGE_SIZE = 50;

@Component({
  selector: 'his-hr-training-report-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, FormsModule, HrNavComponent, ReportViewerComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="dashboard-page">
        <h1>{{ 'reports.training.title' | translate }}</h1>

        <div class="dashboard-page__filters">
          <label class="dashboard-page__field">
            {{ 'reports.filters.reportType' | translate }}
            <select class="dashboard-page__select" [ngModel]="reportType()" (ngModelChange)="onReportTypeChange($event)">
              @for (t of reportTypes(); track t.value) {
                <option [ngValue]="t.value">{{ t.label }}</option>
              }
            </select>
          </label>

          <label class="dashboard-page__field">
            {{ 'common.facility' | translate }}
            <select class="dashboard-page__select" [ngModel]="facilityId()" (ngModelChange)="onFacilityChange($event)">
              <option [ngValue]="null">{{ 'reports.filters.allFacilities' | translate }}</option>
              @for (facility of facilities(); track facility.id) {
                <option [ngValue]="facility.id">{{ facility.name }}</option>
              }
            </select>
          </label>

          @if (facilityId()) {
            <label class="dashboard-page__field">
              {{ 'reports.filters.orgUnit' | translate }}
              <select class="dashboard-page__select" [ngModel]="orgUnitId()" (ngModelChange)="onOrgUnitChange($event)">
                <option [ngValue]="null">{{ 'reports.filters.allOrgUnits' | translate }}</option>
                @for (unit of orgUnits(); track unit.id) {
                  <option [ngValue]="unit.id">{{ unit.name }}</option>
                }
              </select>
            </label>
          }

          <label class="dashboard-page__field">
            {{ 'reports.training.filters.employee' | translate }}
            <select class="dashboard-page__select" [ngModel]="employeeId()" (ngModelChange)="onEmployeeChange($event)">
              <option [ngValue]="null">{{ 'reports.training.filters.allEmployees' | translate }}</option>
              @for (e of employees(); track e.id) {
                <option [ngValue]="e.id">{{ e.employeeNumber }} — {{ e.fullName }}</option>
              }
            </select>
          </label>

          <label class="dashboard-page__field">
            {{ 'reports.training.filters.course' | translate }}
            <select class="dashboard-page__select" [ngModel]="courseId()" (ngModelChange)="onCourseChange($event)">
              <option [ngValue]="null">{{ 'reports.training.filters.allCourses' | translate }}</option>
              @for (c of courses(); track c.id) {
                <option [ngValue]="c.id">{{ c.code }} — {{ c.name }}</option>
              }
            </select>
          </label>

          <label class="dashboard-page__field">
            {{ 'reports.filters.periodStart' | translate }}
            <input class="dashboard-page__select" type="date" [ngModel]="periodStart()" (ngModelChange)="onPeriodStartChange($event)" />
          </label>

          <label class="dashboard-page__field">
            {{ 'reports.filters.periodEnd' | translate }}
            <input class="dashboard-page__select" type="date" [ngModel]="periodEnd()" (ngModelChange)="onPeriodEndChange($event)" />
          </label>

          <label class="dashboard-page__field">
            {{ 'reports.filters.daysAhead' | translate }}
            <input class="dashboard-page__select" type="number" [ngModel]="daysAhead()" (ngModelChange)="onDaysAheadChange($event)" />
          </label>
        </div>

        <his-hr-report-viewer
          [columns]="result()?.columns ?? []"
          [rows]="result()?.rows ?? []"
          [totalCount]="result()?.totalCount ?? 0"
          [pageNumber]="pageNumber()"
          [pageSize]="PAGE_SIZE"
          [loading]="loading()"
          (pageChange)="onPageChange($event)"
          (exportCsv)="exportCsv()"
        />
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../workforce-planning/workforce-planning.page.scss',
})
export class TrainingReportPage {
  private readonly reportsService = inject(ReportsService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly employeeService = inject(EmployeeService);
  private readonly courseService = inject(TrainingCourseService);
  private readonly toastService = inject(ToastService);
  protected readonly translate = inject(TranslateService);

  protected readonly PAGE_SIZE = PAGE_SIZE;
  protected readonly reportTypes = computed(() => {
    this.translate.currentLang();
    return TRAINING_REPORT_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`reports.training.types.${t.translationKey}`) }));
  });

  protected readonly facilities = signal<Facility[]>([]);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly courses = signal<TrainingCourse[]>([]);
  protected readonly reportType = signal<number>(1);
  protected readonly facilityId = signal<string | null>(null);
  protected readonly orgUnitId = signal<string | null>(null);
  protected readonly employeeId = signal<string | null>(null);
  protected readonly courseId = signal<string | null>(null);
  protected readonly periodStart = signal<string>('');
  protected readonly periodEnd = signal<string>('');
  protected readonly daysAhead = signal(90);
  protected readonly pageNumber = signal(1);
  protected readonly result = signal<ReportResultDto | null>(null);
  protected readonly loading = signal(false);

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.courseService.list(null, null, true, 1, 200).subscribe((page) => this.courses.set([...page.items]));
    this.load();
  }

  protected onFacilityChange(value: string | null): void {
    this.facilityId.set(value);
    this.orgUnitId.set(null);
    this.orgUnits.set([]);
    this.pageNumber.set(1);

    if (value) {
      this.orgUnitService.list(value, null, false, 1, 200).subscribe((page) => this.orgUnits.set([...page.items]));
    }

    this.load();
  }

  protected onReportTypeChange(value: number): void {
    this.reportType.set(value);
    this.pageNumber.set(1);
    this.load();
  }

  protected onOrgUnitChange(value: string | null): void {
    this.orgUnitId.set(value);
    this.pageNumber.set(1);
    this.load();
  }

  protected onEmployeeChange(value: string | null): void {
    this.employeeId.set(value);
    this.pageNumber.set(1);
    this.load();
  }

  protected onCourseChange(value: string | null): void {
    this.courseId.set(value);
    this.pageNumber.set(1);
    this.load();
  }

  protected onPeriodStartChange(value: string): void {
    this.periodStart.set(value);
    this.pageNumber.set(1);
    this.load();
  }

  protected onPeriodEndChange(value: string): void {
    this.periodEnd.set(value);
    this.pageNumber.set(1);
    this.load();
  }

  protected onDaysAheadChange(value: number): void {
    this.daysAhead.set(value || 90);
    this.pageNumber.set(1);
    this.load();
  }

  protected onPageChange(pageNumber: number): void {
    this.pageNumber.set(pageNumber);
    this.load();
  }

  private buildParams() {
    return {
      reportType: this.reportType(),
      orgUnitId: this.orgUnitId(),
      facilityId: this.facilityId(),
      employeeId: this.employeeId(),
      courseId: this.courseId(),
      periodStart: this.periodStart() || null,
      periodEnd: this.periodEnd() || null,
      daysAhead: this.daysAhead(),
      pageNumber: this.pageNumber(),
      pageSize: PAGE_SIZE,
    };
  }

  protected exportCsv(): void {
    this.reportsService.downloadCsv('/hr/reports/training', this.buildParams(), 'training-report');
  }

  private load(): void {
    this.loading.set(true);

    this.reportsService.getTrainingReport(this.buildParams()).subscribe({
      next: (result) => {
        this.result.set(result);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('reports.training.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
