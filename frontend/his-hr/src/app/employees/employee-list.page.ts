import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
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
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, RouterLink, SelectModule, TableModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="employee-list">
        <header class="employee-list__header">
          <h1>{{ 'employees.list.title' | translate }}</h1>
          <gl-button routerLink="/employees/new">{{ 'employees.list.new' | translate }}</gl-button>
        </header>

        <div class="employee-list__filters">
          <gl-input
            [label]="'common.search' | translate"
            [placeholder]="'employees.list.searchPlaceholder' | translate"
            [ngModel]="search()"
            (ngModelChange)="onSearchChange($event)"
          />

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
        </div>

        <p-table [value]="employees()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>{{ 'employees.list.columnEmployeeNumber' | translate }}</th>
              <th>{{ 'common.name' | translate }}</th>
              <th>{{ 'employees.list.columnPosition' | translate }}</th>
              <th>{{ 'employees.list.columnJob' | translate }}</th>
              <th>{{ 'employees.list.columnManager' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-employee>
            <tr (click)="edit(employee)" class="employee-list__row">
              <td class="employee-list__code">{{ employee.employeeNumber }}</td>
              <td>{{ employee.fullName }}</td>
              <td>{{ employee.currentPositionCode }}</td>
              <td>{{ employee.currentJobName }}</td>
              <td>{{ employee.currentManagerName || '—' }}</td>
              <td>{{ statusKey(employee.employmentStatus) | translate }}</td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="6" class="employee-list__loading">{{ 'employees.list.noResults' | translate }}</td></tr>
          </ng-template>
        </p-table>

        @if (totalCount() > 0) {
          <div class="employee-list__pager">
            <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">{{ 'common.previous' | translate }}</gl-button>
            <span class="employee-list__pager-label">{{ translate.instant('common.pageOf', { page: pageNumber(), total: totalPages() }) }}</span>
            <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">{{ 'common.next' | translate }}</gl-button>
          </div>
        }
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
  protected readonly totalPages = signal(1);

  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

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
    clearTimeout(this.searchDebounce);
    this.searchDebounce = setTimeout(() => {
      this.pageNumber.set(1);
      this.load();
    }, 300);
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
          this.totalPages.set(Math.max(page.totalPages, 1));
          this.loading.set(false);
        },
        error: () => {
          this.toastService.error(this.translate.instant('employees.toast.loadFailed'));
          this.loading.set(false);
        },
      });
  }
}
