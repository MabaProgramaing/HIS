import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { FormsModule } from '@angular/forms';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { CostCenter } from './cost-center.models';
import { CostCenterService } from './cost-center.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-cost-center-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, RouterLink, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="cost-center-list">
        <header class="cost-center-list__header">
          <h1>Cost Centers</h1>
          <gl-button routerLink="/cost-centers/new">+ New Cost Center</gl-button>
        </header>

        <div class="cost-center-list__filters">
          <gl-input
            label="Search"
            placeholder="Search by code or name..."
            [ngModel]="search()"
            (ngModelChange)="onSearchChange($event)"
          />

          <label class="cost-center-list__field">
            Facility
            <select class="cost-center-list__select" [ngModel]="facilityId()" (ngModelChange)="onFacilityChange($event)">
              <option [ngValue]="null">All facilities</option>
              @for (facility of facilities(); track facility.id) {
                <option [ngValue]="facility.id">{{ facility.name }}</option>
              }
            </select>
          </label>
        </div>

        <div class="cost-center-list__table-wrap">
          <table class="cost-center-list__table">
            <thead>
              <tr>
                <th>Code</th>
                <th>Name</th>
                <th>Facility</th>
                <th>Status</th>
              </tr>
            </thead>
            <tbody>
              @if (loading()) {
                <tr><td colspan="4" class="cost-center-list__loading">Loading...</td></tr>
              } @else if (costCenters().length === 0) {
                <tr><td colspan="4" class="cost-center-list__loading">No cost centers found.</td></tr>
              } @else {
                @for (cc of costCenters(); track cc.id) {
                  <tr (click)="edit(cc)" class="cost-center-list__row">
                    <td class="cost-center-list__code">{{ cc.code }}</td>
                    <td>{{ cc.name }}</td>
                    <td>{{ cc.facilityName }}</td>
                    <td>{{ cc.isActive ? 'Active' : 'Inactive' }}</td>
                  </tr>
                }
              }
            </tbody>
          </table>
        </div>

        @if (totalCount() > 0) {
          <div class="cost-center-list__pager">
            <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">Previous</gl-button>
            <span class="cost-center-list__pager-label">Page {{ pageNumber() }} of {{ totalPages() }}</span>
            <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">Next</gl-button>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './cost-center-list.page.scss',
})
export class CostCenterListPage {
  private readonly costCenterService = inject(CostCenterService);
  private readonly facilityService = inject(FacilityService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);

  protected readonly costCenters = signal<CostCenter[]>([]);
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly search = signal('');
  protected readonly facilityId = signal<string | null>(null);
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

  protected edit(costCenter: CostCenter): void {
    this.router.navigate(['/cost-centers', costCenter.id]);
  }

  private load(): void {
    this.loading.set(true);

    this.costCenterService.list(this.facilityId(), this.search() || null, false, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.costCenters.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.totalPages.set(Math.max(page.totalPages, 1));
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load cost centers.');
        this.loading.set(false);
      },
    });
  }
}
