import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import { FormsModule } from '@angular/forms';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { WorkloadAssessment } from './workload-assessment.models';
import { WorkloadAssessmentService } from './workload-assessment.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-workload-assessment-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, FormsModule, RouterLink, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="we-list">
        <header class="we-list__header">
          <h1>Workload Assessments</h1>
          <gl-button routerLink="/workload-assessments/new">+ New Assessment</gl-button>
        </header>

        <div class="we-list__filters">
          <label class="we-list__field">
            Facility
            <select class="we-list__select" [ngModel]="facilityId()" (ngModelChange)="onFacilityChange($event)">
              <option [ngValue]="null">All facilities</option>
              @for (facility of facilities(); track facility.id) {
                <option [ngValue]="facility.id">{{ facility.name }}</option>
              }
            </select>
          </label>

          @if (facilityId()) {
            <label class="we-list__field">
              Org Unit
              <select class="we-list__select" [ngModel]="orgUnitId()" (ngModelChange)="onOrgUnitChange($event)">
                <option [ngValue]="null">All org units</option>
                @for (unit of orgUnits(); track unit.id) {
                  <option [ngValue]="unit.id">{{ unit.name }}</option>
                }
              </select>
            </label>
          }
        </div>

        <div class="we-list__table-wrap">
          <table class="we-list__table">
            <thead>
              <tr>
                <th>Org Unit</th>
                <th>Period Start</th>
                <th>Period End</th>
                <th>Notes</th>
                <th class="master-data-page__actions-col">Actions</th>
              </tr>
            </thead>
            <tbody>
              @if (loading()) {
                <tr><td colspan="5" class="we-list__loading">Loading...</td></tr>
              } @else if (assessments().length === 0) {
                <tr><td colspan="5" class="we-list__loading">No workload assessments found.</td></tr>
              } @else {
                @for (a of assessments(); track a.id) {
                  <tr>
                    <td>{{ a.orgUnitName }}</td>
                    <td>{{ a.periodStart }}</td>
                    <td>{{ a.periodEnd }}</td>
                    <td>{{ a.notes ?? '—' }}</td>
                    <td class="master-data-page__actions-col">
                      <gl-button variant="ghost" (pressed)="edit(a)">Edit</gl-button>
                      <gl-button variant="ghost" (pressed)="viewRequiredStaffing(a)">Required Staffing</gl-button>
                    </td>
                  </tr>
                }
              }
            </tbody>
          </table>
        </div>

        @if (totalCount() > 0) {
          <div class="we-list__pager">
            <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">Previous</gl-button>
            <span class="we-list__pager-label">Page {{ pageNumber() }} of {{ totalPages() }}</span>
            <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">Next</gl-button>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrls: ['../workforce-establishments/workforce-establishment-list.page.scss', '../oppe/oppe.page.scss'],
})
export class WorkloadAssessmentListPage {
  private readonly assessmentService = inject(WorkloadAssessmentService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);

  protected readonly assessments = signal<WorkloadAssessment[]>([]);
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly facilityId = signal<string | null>(null);
  protected readonly orgUnitId = signal<string | null>(null);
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

  protected edit(assessment: WorkloadAssessment): void {
    this.router.navigate(['/workload-assessments', assessment.id]);
  }

  protected viewRequiredStaffing(assessment: WorkloadAssessment): void {
    this.router.navigate(['/workload-assessments', assessment.id, 'required-staffing']);
  }

  private load(): void {
    this.loading.set(true);

    this.assessmentService.list(this.orgUnitId(), null, null, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.assessments.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.totalPages.set(Math.max(page.totalPages, 1));
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load workload assessments.');
        this.loading.set(false);
      },
    });
  }
}
