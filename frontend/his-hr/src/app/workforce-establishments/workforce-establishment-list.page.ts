import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { FormsModule } from '@angular/forms';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { WorkforceEstablishment } from './workforce-establishment.models';
import { WorkforceEstablishmentService } from './workforce-establishment.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-workforce-establishment-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, FormsModule, RouterLink, SelectModule, TableModule, TagModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="we-list">
        <header class="we-list__header">
          <h1>Workforce Establishment</h1>
          <gl-button routerLink="/workforce-establishments/new">+ New Plan</gl-button>
        </header>

        <div class="we-list__filters">
          <label class="we-list__field" for="we-sel-1">
            Facility
            <p-select
                inputId="we-sel-1"
                [ngModel]="facilityId()"
                (ngModelChange)="onFacilityChange($event)"
                [options]="facilities()"
                optionLabel="name"
                optionValue="id"
                placeholder="All facilities"
                [showClear]="true"
                fluid
              />
            </label>

          @if (facilityId()) {
            <label class="we-list__field" for="we-sel-2">
              Org Unit
              <p-select
                inputId="we-sel-2"
                [ngModel]="orgUnitId()"
                (ngModelChange)="onOrgUnitChange($event)"
                [options]="orgUnits()"
                optionLabel="name"
                optionValue="id"
                placeholder="All org units"
                [showClear]="true"
                fluid
              />
            </label>
          }
        </div>

        <p-table [value]="establishments()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>Job</th>
              <th>Org Unit</th>
              <th>Facility</th>
              <th>Approved</th>
              <th>Filled</th>
              <th>Effective From</th>
              <th>Status</th>
            </tr>
          </ng-template>
          <ng-template #body let-we>
            <tr (click)="edit(we)" class="we-list__row">
              <td>{{ we.jobName }}</td>
              <td>{{ we.orgUnitName }}</td>
              <td>{{ we.facilityName }}</td>
              <td>{{ we.approvedHeadcount }}</td>
              <td [class.we-list__filled--over]="we.filledHeadcount > we.approvedHeadcount">{{ we.filledHeadcount }}</td>
              <td>{{ we.effectiveFrom }}</td>
              <td><p-tag [severity]="we.isActive ? 'success' : 'secondary'" [value]="we.isActive ? 'Active' : 'Inactive'" /></td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="7" class="we-list__loading">No workforce establishment plans found.</td></tr>
          </ng-template>
        </p-table>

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
  styleUrl: './workforce-establishment-list.page.scss',
})
export class WorkforceEstablishmentListPage {
  private readonly weService = inject(WorkforceEstablishmentService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);

  protected readonly establishments = signal<WorkforceEstablishment[]>([]);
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

  protected edit(we: WorkforceEstablishment): void {
    this.router.navigate(['/workforce-establishments', we.id]);
  }

  private load(): void {
    this.loading.set(true);

    this.weService.list(this.facilityId(), this.orgUnitId(), false, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.establishments.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.totalPages.set(Math.max(page.totalPages, 1));
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load workforce establishment plans.');
        this.loading.set(false);
      },
    });
  }
}
