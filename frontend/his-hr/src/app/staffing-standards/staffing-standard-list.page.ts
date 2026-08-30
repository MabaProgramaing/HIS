import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { FormsModule } from '@angular/forms';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { StaffingStandard, WORKLOAD_METRIC_TYPES } from './staffing-standard.models';
import { StaffingStandardService } from './staffing-standard.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-staffing-standard-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, FormsModule, RouterLink, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="we-list">
        <header class="we-list__header">
          <h1>{{ 'staffingStandards.list.title' | translate }}</h1>
          <gl-button routerLink="/staffing-standards/new">{{ 'staffingStandards.list.new' | translate }}</gl-button>
        </header>

        <div class="we-list__filters">
          <label class="we-list__field">
            {{ 'common.facility' | translate }}
            <select class="we-list__select" [ngModel]="facilityId()" (ngModelChange)="onFacilityChange($event)">
              <option [ngValue]="null">{{ 'staffingStandards.list.allFacilities' | translate }}</option>
              @for (facility of facilities(); track facility.id) {
                <option [ngValue]="facility.id">{{ facility.name }}</option>
              }
            </select>
          </label>

          @if (facilityId()) {
            <label class="we-list__field">
              {{ 'staffingStandards.list.orgUnit' | translate }}
              <select class="we-list__select" [ngModel]="orgUnitId()" (ngModelChange)="onOrgUnitChange($event)">
                <option [ngValue]="null">{{ 'staffingStandards.list.allOrgUnits' | translate }}</option>
                @for (unit of orgUnits(); track unit.id) {
                  <option [ngValue]="unit.id">{{ unit.name }}</option>
                }
              </select>
            </label>
          }

          <label class="we-list__field">
            {{ 'staffingStandards.list.metricType' | translate }}
            <select class="we-list__select" [ngModel]="metricType()" (ngModelChange)="onMetricTypeChange($event)">
              <option [ngValue]="null">{{ 'staffingStandards.list.allMetricTypes' | translate }}</option>
              @for (metric of metricTypes(); track metric.value) {
                <option [ngValue]="metric.value">{{ metric.label }}</option>
              }
            </select>
          </label>
        </div>

        <div class="we-list__table-wrap">
          <table class="we-list__table">
            <thead>
              <tr>
                <th>{{ 'staffingStandards.list.columnJob' | translate }}</th>
                <th>{{ 'staffingStandards.list.orgUnit' | translate }}</th>
                <th>{{ 'staffingStandards.list.metricType' | translate }}</th>
                <th>{{ 'staffingStandards.list.columnUnitsPerStaff' | translate }}</th>
                <th>{{ 'staffingStandards.list.columnEffectiveFrom' | translate }}</th>
                <th>{{ 'staffingStandards.list.columnEffectiveTo' | translate }}</th>
                <th>{{ 'common.status' | translate }}</th>
              </tr>
            </thead>
            <tbody>
              @if (loading()) {
                <tr><td colspan="7" class="we-list__loading">{{ 'staffingStandards.list.loading' | translate }}</td></tr>
              } @else if (standards().length === 0) {
                <tr><td colspan="7" class="we-list__loading">{{ 'staffingStandards.list.noResults' | translate }}</td></tr>
              } @else {
                @for (s of standards(); track s.id) {
                  <tr (click)="edit(s)" class="we-list__row">
                    <td>{{ s.jobName }}</td>
                    <td>{{ s.orgUnitName }}</td>
                    <td>{{ metricTypeLabel(s.metricType) }}</td>
                    <td>{{ s.workloadUnitsPerStaff }}</td>
                    <td>{{ s.effectiveFrom }}</td>
                    <td>{{ s.effectiveTo ?? '—' }}</td>
                    <td>{{ (s.isActive ? 'common.active' : 'common.inactive') | translate }}</td>
                  </tr>
                }
              }
            </tbody>
          </table>
        </div>

        @if (totalCount() > 0) {
          <div class="we-list__pager">
            <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">{{ 'common.previous' | translate }}</gl-button>
            <span class="we-list__pager-label">{{ translate.instant('common.pageOf', { page: pageNumber(), total: totalPages() }) }}</span>
            <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">{{ 'common.next' | translate }}</gl-button>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../workforce-establishments/workforce-establishment-list.page.scss',
})
export class StaffingStandardListPage {
  private readonly standardService = inject(StaffingStandardService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  protected readonly translate = inject(TranslateService);

  protected readonly metricTypes = computed(() => {
    this.translate.currentLang();
    return WORKLOAD_METRIC_TYPES.map((m) => ({ value: m.value, label: this.translate.instant(`staffingStandards.metricTypes.${m.translationKey}`) }));
  });

  protected readonly standards = signal<StaffingStandard[]>([]);
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly facilityId = signal<string | null>(null);
  protected readonly orgUnitId = signal<string | null>(null);
  protected readonly metricType = signal<number | null>(null);
  protected readonly loading = signal(false);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly totalPages = signal(1);

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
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

  protected onOrgUnitChange(value: string | null): void {
    this.orgUnitId.set(value);
    this.pageNumber.set(1);
    this.load();
  }

  protected onMetricTypeChange(value: number | null): void {
    this.metricType.set(value);
    this.pageNumber.set(1);
    this.load();
  }

  protected previousPage(): void {
    if (this.pageNumber() > 1) {
      this.pageNumber.update((page) => page - 1);
      this.load();
    }
  }

  protected nextPage(): void {
    if (this.pageNumber() < this.totalPages()) {
      this.pageNumber.update((page) => page + 1);
      this.load();
    }
  }

  protected edit(standard: StaffingStandard): void {
    this.router.navigate(['/staffing-standards', standard.id]);
  }

  protected metricTypeLabel(name: string): string {
    const metric = WORKLOAD_METRIC_TYPES.find((m) => m.name === name);
    return metric ? this.translate.instant(`staffingStandards.metricTypes.${metric.translationKey}`) : name;
  }

  private load(): void {
    this.loading.set(true);

    this.standardService
      .list(this.orgUnitId(), null, this.metricType(), false, this.pageNumber(), PAGE_SIZE)
      .subscribe({
        next: (page) => {
          this.standards.set([...page.items]);
          this.totalCount.set(page.totalCount);
          this.totalPages.set(Math.max(page.totalPages, 1));
          this.loading.set(false);
        },
        error: () => {
          this.toastService.error(this.translate.instant('staffingStandards.toast.loadFailed'));
          this.loading.set(false);
        },
      });
  }
}
