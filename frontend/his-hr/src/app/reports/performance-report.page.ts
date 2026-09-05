import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { PerformanceReviewCycle } from '../performance-review-cycles/performance-review-cycles.models';
import { PerformanceReviewCycleService } from '../performance-review-cycles/performance-review-cycles.service';
import { PERFORMANCE_REPORT_TYPES, ReportResultDto } from './report.models';
import { ReportsService } from './reports.service';
import { ReportViewerComponent } from './report-viewer.component';

const PAGE_SIZE = 50;

@Component({
  selector: 'his-hr-performance-report-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, FormsModule, HrNavComponent, ReportViewerComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="dashboard-page">
        <h1>{{ 'reports.performance.title' | translate }}</h1>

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
            {{ 'reports.performance.filters.reviewCycle' | translate }}
            <select class="dashboard-page__select" [ngModel]="cycleId()" (ngModelChange)="onCycleChange($event)">
              <option [ngValue]="null">{{ 'reports.performance.filters.allCycles' | translate }}</option>
              @for (cycle of cycles(); track cycle.id) {
                <option [ngValue]="cycle.id">{{ cycle.name }}</option>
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
            {{ 'reports.performance.filters.highPerformerThreshold' | translate }}
            <input class="dashboard-page__select" type="number" step="0.1" [ngModel]="highPerformerThreshold()" (ngModelChange)="onHighThresholdChange($event)" />
          </label>

          <label class="dashboard-page__field">
            {{ 'reports.performance.filters.lowPerformerThreshold' | translate }}
            <input class="dashboard-page__select" type="number" step="0.1" [ngModel]="lowPerformerThreshold()" (ngModelChange)="onLowThresholdChange($event)" />
          </label>

          <label class="dashboard-page__checkbox">
            <input type="checkbox" [ngModel]="openPipsOnly()" (ngModelChange)="onOpenPipsOnlyChange($event)" />
            {{ 'reports.performance.filters.openPipsOnly' | translate }}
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
export class PerformanceReportPage {
  private readonly reportsService = inject(ReportsService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly cycleService = inject(PerformanceReviewCycleService);
  private readonly toastService = inject(ToastService);
  protected readonly translate = inject(TranslateService);

  protected readonly PAGE_SIZE = PAGE_SIZE;
  protected readonly reportTypes = computed(() => {
    this.translate.currentLang();
    return PERFORMANCE_REPORT_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`reports.performance.types.${t.translationKey}`) }));
  });

  protected readonly facilities = signal<Facility[]>([]);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly cycles = signal<PerformanceReviewCycle[]>([]);
  protected readonly reportType = signal<number>(1);
  protected readonly cycleId = signal<string | null>(null);
  protected readonly facilityId = signal<string | null>(null);
  protected readonly orgUnitId = signal<string | null>(null);
  protected readonly highPerformerThreshold = signal(4.0);
  protected readonly lowPerformerThreshold = signal(2.5);
  protected readonly openPipsOnly = signal(false);
  protected readonly pageNumber = signal(1);
  protected readonly result = signal<ReportResultDto | null>(null);
  protected readonly loading = signal(false);

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.cycleService.list(null, 1, 200).subscribe((page) => this.cycles.set([...page.items]));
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

  protected onCycleChange(value: string | null): void {
    this.cycleId.set(value);
    this.pageNumber.set(1);
    this.load();
  }

  protected onOrgUnitChange(value: string | null): void {
    this.orgUnitId.set(value);
    this.pageNumber.set(1);
    this.load();
  }

  protected onHighThresholdChange(value: number): void {
    this.highPerformerThreshold.set(value || 4.0);
    this.pageNumber.set(1);
    this.load();
  }

  protected onLowThresholdChange(value: number): void {
    this.lowPerformerThreshold.set(value || 2.5);
    this.pageNumber.set(1);
    this.load();
  }

  protected onOpenPipsOnlyChange(value: boolean): void {
    this.openPipsOnly.set(value);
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
      cycleId: this.cycleId(),
      orgUnitId: this.orgUnitId(),
      facilityId: this.facilityId(),
      highPerformerThreshold: this.highPerformerThreshold(),
      lowPerformerThreshold: this.lowPerformerThreshold(),
      openPipsOnly: this.openPipsOnly(),
      pageNumber: this.pageNumber(),
      pageSize: PAGE_SIZE,
    };
  }

  protected exportCsv(): void {
    this.reportsService.downloadCsv('/hr/reports/performance', this.buildParams(), 'performance-report');
  }

  private load(): void {
    this.loading.set(true);

    this.reportsService.getPerformanceReport(this.buildParams()).subscribe({
      next: (result) => {
        this.result.set(result);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('reports.performance.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
