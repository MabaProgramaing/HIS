import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { FormsModule } from '@angular/forms';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { Position } from './position.models';
import { PositionService } from './position.service';

const PAGE_SIZE = 20;
const STATUSES = ['Vacant', 'Filled', 'Frozen', 'Abolished'];

@Component({
  selector: 'his-hr-position-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, RouterLink, SelectModule, TableModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="position-list">
        <header class="position-list__header">
          <h1>Positions</h1>
          <gl-button routerLink="/positions/new">+ New Position</gl-button>
        </header>

        <div class="position-list__filters">
          <gl-input
            label="Search"
            placeholder="Search by code..."
            [ngModel]="search()"
            (ngModelChange)="onSearchChange($event)"
          />

          <label class="position-list__field" for="position-list-sel-1">
            Facility
            <p-select
                inputId="position-list-sel-1"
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
            <label class="position-list__field" for="position-list-sel-2">
              Org Unit
              <p-select
                inputId="position-list-sel-2"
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

          <label class="position-list__field" for="position-status-filter">
            Status
            <p-select
              inputId="position-status-filter"
              [options]="statuses"
              [ngModel]="status()"
              (ngModelChange)="onStatusChange($event)"
              placeholder="All statuses"
              [showClear]="true"
              fluid
            />
          </label>
        </div>

        <p-table [value]="positions()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>Code</th>
              <th>Job</th>
              <th>Org Unit</th>
              <th>FTE</th>
              <th>Type</th>
              <th>Status</th>
            </tr>
          </ng-template>
          <ng-template #body let-position>
            <tr (click)="edit(position)" class="position-list__row">
              <td class="position-list__code">{{ position.code }}</td>
              <td>{{ position.jobName }}</td>
              <td>{{ position.orgUnitName }}</td>
              <td>{{ position.fte }}</td>
              <td>{{ position.employmentType }}</td>
              <td>
                <span class="position-list__status" [attr.data-status]="position.status">{{ position.status }}</span>
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="6" class="position-list__loading">No positions found.</td></tr>
          </ng-template>
        </p-table>

        @if (totalCount() > 0) {
          <div class="position-list__pager">
            <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">Previous</gl-button>
            <span class="position-list__pager-label">Page {{ pageNumber() }} of {{ totalPages() }}</span>
            <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">Next</gl-button>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './position-list.page.scss',
})
export class PositionListPage {
  private readonly positionService = inject(PositionService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);

  protected readonly statuses = STATUSES;
  protected readonly positions = signal<Position[]>([]);
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly search = signal('');
  protected readonly facilityId = signal<string | null>(null);
  protected readonly orgUnitId = signal<string | null>(null);
  protected readonly status = signal<string | null>(null);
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

  protected onStatusChange(value: string | null): void {
    this.status.set(value);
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

  protected edit(position: Position): void {
    this.router.navigate(['/positions', position.id]);
  }

  private load(): void {
    this.loading.set(true);

    this.positionService
      .list(this.facilityId(), this.orgUnitId(), this.status(), this.search() || null, false, this.pageNumber(), PAGE_SIZE)
      .subscribe({
        next: (page) => {
          this.positions.set([...page.items]);
          this.totalCount.set(page.totalCount);
          this.totalPages.set(Math.max(page.totalPages, 1));
          this.loading.set(false);
        },
        error: () => {
          this.toastService.error('Failed to load positions.');
          this.loading.set(false);
        },
      });
  }
}
