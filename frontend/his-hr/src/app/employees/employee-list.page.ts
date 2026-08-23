import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { FormsModule } from '@angular/forms';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { Employee } from './employee.models';
import { EmployeeService } from './employee.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-employee-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, RouterLink, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="employee-list">
        <header class="employee-list__header">
          <h1>Employees</h1>
          <gl-button routerLink="/employees/new">+ Hire Employee</gl-button>
        </header>

        <div class="employee-list__filters">
          <gl-input
            label="Search"
            placeholder="Name or employee number..."
            [ngModel]="search()"
            (ngModelChange)="onSearchChange($event)"
          />

          <label class="employee-list__field">
            Facility
            <select class="employee-list__select" [ngModel]="facilityId()" (ngModelChange)="onFacilityChange($event)">
              <option [ngValue]="null">All facilities</option>
              @for (facility of facilities(); track facility.id) {
                <option [ngValue]="facility.id">{{ facility.name }}</option>
              }
            </select>
          </label>

          @if (facilityId()) {
            <label class="employee-list__field">
              Org Unit
              <select class="employee-list__select" [ngModel]="orgUnitId()" (ngModelChange)="onOrgUnitChange($event)">
                <option [ngValue]="null">All org units</option>
                @for (unit of orgUnits(); track unit.id) {
                  <option [ngValue]="unit.id">{{ unit.name }}</option>
                }
              </select>
            </label>
          }
        </div>

        <div class="employee-list__table-wrap">
          <table class="employee-list__table">
            <thead>
              <tr>
                <th>Employee #</th>
                <th>Name</th>
                <th>Position</th>
                <th>Job</th>
                <th>Manager</th>
                <th>Status</th>
              </tr>
            </thead>
            <tbody>
              @if (loading()) {
                <tr><td colspan="6" class="employee-list__loading">Loading...</td></tr>
              } @else if (employees().length === 0) {
                <tr><td colspan="6" class="employee-list__loading">No employees found.</td></tr>
              } @else {
                @for (employee of employees(); track employee.id) {
                  <tr (click)="edit(employee)" class="employee-list__row">
                    <td class="employee-list__code">{{ employee.employeeNumber }}</td>
                    <td>{{ employee.fullName }}</td>
                    <td>{{ employee.currentPositionCode }}</td>
                    <td>{{ employee.currentJobName }}</td>
                    <td>{{ employee.currentManagerName || '—' }}</td>
                    <td>{{ employee.employmentStatus }}</td>
                  </tr>
                }
              }
            </tbody>
          </table>
        </div>

        @if (totalCount() > 0) {
          <div class="employee-list__pager">
            <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">Previous</gl-button>
            <span class="employee-list__pager-label">Page {{ pageNumber() }} of {{ totalPages() }}</span>
            <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">Next</gl-button>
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

  protected onSearchChange(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = setTimeout(() => {
      this.pageNumber.set(1);
      this.load();
    }, 300);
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
          this.toastService.error('Failed to load employees.');
          this.loading.set(false);
        },
      });
  }
}
