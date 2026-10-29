import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableComponent, DataTableFiltersDirective,
  ToastService, type DataTableColumn,
  statusBadgeTone,
} from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { EMPLOYMENT_STATUSES, Employee } from './employee.models';
import { EmployeeService } from './employee.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-employee-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, ButtonComponent, FormsModule, RouterLink, SelectModule,
    DataTableComponent, DataTableFiltersDirective, HrNavComponent, TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="employee-list">
        <gl-data-table
          [items]="employees()"
          [columns]="columns()"
          [loading]="loading()"
          [totalCount]="totalCount()"
          [pageSize]="pageSize"
          [pageIndex]="pageNumber() - 1"
          [clickableRows]="true"
          [rowKey]="'id'"
          [title]="'employees.list.title' | translate"
          [searchable]="true"
          [search]="search()"
          (searchChange)="onSearchChange($event)"
          [showFiltersButton]="true"
          [activeFilterSummary]="activeFilterSummary()"
          (clearFilters)="clearFilters()"
          (pageChange)="onPageChange($event)"
          (rowClick)="edit($event)"
        >
          <gl-button toolbar-actions routerLink="/employees/new">{{ 'employees.list.new' | translate }}</gl-button>
          <ng-template glFilters>
            <label class="employee-list__field" for="emp-sel-1">
              {{ 'common.facility' | translate }}
              <p-select
                  inputId="emp-sel-1"
                  [ngModel]="facilityId()"
                  (ngModelChange)="onFacilityChange($event)"
                  [options]="facilities()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'employees.list.allFacilities' | translate"
                  [showClear]="true"
                  fluid
                />
              </label>

            @if (facilityId()) {
              <label class="employee-list__field" for="emp-sel-2">
                {{ 'employees.fields.orgUnit' | translate }}
                <p-select
                  inputId="emp-sel-2"
                  [ngModel]="orgUnitId()"
                  (ngModelChange)="onOrgUnitChange($event)"
                  [options]="orgUnits()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'employees.list.allOrgUnits' | translate"
                  [showClear]="true"
                  fluid
                />
              </label>
            }
          </ng-template>
        </gl-data-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './employee-list.page.scss',
})
export class EmployeeListPage {
  private readonly employeeService = inject(EmployeeService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  protected readonly translate = inject(TranslateService);

  protected readonly employees = signal<Employee[]>([]);
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly search = signal('');
  protected readonly facilityId = signal<string | null>(null);
  protected readonly orgUnitId = signal<string | null>(null);
  protected readonly loading = signal(false);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly pageSize = PAGE_SIZE;

  protected readonly activeFilterSummary = computed(() => {
    const summary: string[] = [];
    const facility = this.facilities().find((f) => f.id === this.facilityId());
    if (facility) summary.push(facility.name);
    const orgUnit = this.orgUnits().find((o) => o.id === this.orgUnitId());
    if (orgUnit) summary.push(orgUnit.name);
    return summary;
  });

  protected readonly columns = computed<DataTableColumn<Employee>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'employeeNumber', header: this.translate.instant('employees.list.columnEmployeeNumber'), alwaysVisible: true, cell: (row) => row.employeeNumber },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.fullName },
      { key: 'position', header: this.translate.instant('employees.list.columnPosition'), cell: (row) => row.currentPositionCode },
      { key: 'job', header: this.translate.instant('employees.list.columnJob'), cell: (row) => row.currentJobName },
      { key: 'manager', header: this.translate.instant('employees.list.columnManager'), cell: (row) => row.currentManagerName || '—' },
      { key: 'status', header: this.translate.instant('common.status'), cell: (row) => this.translate.instant(this.statusKey(row.employmentStatus)), tone: (row) => statusBadgeTone(row.employmentStatus) },
    ];
  });

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.load();
  }

  /** Maps a raw `EmploymentStatus` enum name (e.g. "OnLeave") from the API to its i18n key. */
  protected statusKey(name: string): string {
    const translationKey = EMPLOYMENT_STATUSES.find((s) => s.name === name)?.translationKey ?? `${name.charAt(0).toLowerCase()}${name.slice(1)}`;
    return `employees.types.employmentStatuses.${translationKey}`;
  }

  protected onSearchChange(value: string): void {
    this.search.set(value);
    this.pageNumber.set(1);
    this.load();
  }

  protected onFacilityChange(value: string | null | undefined): void {
    this.facilityId.set(value ?? null);
    this.orgUnitId.set(null);
    this.orgUnits.set([]);
    this.pageNumber.set(1);

    if (value) {
      this.orgUnitService.list(value, null, false, 1, 200).subscribe((page) => this.orgUnits.set([...page.items]));
    }

    this.load();
  }

  protected onOrgUnitChange(value: string | null | undefined): void {
    this.orgUnitId.set(value ?? null);
    this.pageNumber.set(1);
    this.load();
  }

  protected onPageChange(pageIndex: number): void {
    this.pageNumber.set(pageIndex + 1);
    this.load();
  }

  protected clearFilters(): void {
    this.facilityId.set(null);
    this.orgUnitId.set(null);
    this.orgUnits.set([]);
    this.pageNumber.set(1);
    this.load();
  }

  protected edit(employee: Employee): void {
    this.router.navigate(['/employees', employee.id]);
  }

  private load(): void {
    this.loading.set(true);

    this.employeeService
      .list(this.facilityId(), this.orgUnitId(), this.search() || null, false, this.pageNumber(), PAGE_SIZE)
      .subscribe({
        next: (page) => {
          this.employees.set([...page.items]);
          this.totalCount.set(page.totalCount);
          this.loading.set(false);
        },
        error: () => {
          this.toastService.error(this.translate.instant('employees.toast.loadFailed'));
          this.loading.set(false);
        },
      });
  }
}
