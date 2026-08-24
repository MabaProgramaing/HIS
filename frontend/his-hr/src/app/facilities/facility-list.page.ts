import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { FormsModule } from '@angular/forms';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Organization } from '../organizations/organization.models';
import { OrganizationService } from '../organizations/organization.service';
import { FACILITY_TYPES, Facility } from './facility.models';
import { FacilityService } from './facility.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-facility-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, RouterLink, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="facility-list">
        <header class="facility-list__header">
          <h1>Facilities</h1>
          <gl-button routerLink="/facilities/new">+ New Facility</gl-button>
        </header>

        <div class="facility-list__filters">
          <gl-input
            label="Search"
            placeholder="Search by code or name..."
            [ngModel]="search()"
            (ngModelChange)="onSearchChange($event)"
          />

          <label class="facility-list__field">
            Organization
            <select class="facility-list__select" [ngModel]="organizationId()" (ngModelChange)="onOrganizationChange($event)">
              <option [ngValue]="null">All organizations</option>
              @for (org of organizations(); track org.id) {
                <option [ngValue]="org.id">{{ org.name }}</option>
              }
            </select>
          </label>
        </div>

        <div class="facility-list__table-wrap">
          <table class="facility-list__table">
            <thead>
              <tr>
                <th>Code</th>
                <th>Name</th>
                <th>Organization</th>
                <th>Type</th>
                <th>City</th>
                <th>Status</th>
              </tr>
            </thead>
            <tbody>
              @if (loading()) {
                <tr><td colspan="6" class="facility-list__loading">Loading...</td></tr>
              } @else if (facilities().length === 0) {
                <tr><td colspan="6" class="facility-list__loading">No facilities found.</td></tr>
              } @else {
                @for (facility of facilities(); track facility.id) {
                  <tr (click)="edit(facility)" class="facility-list__row">
                    <td class="facility-list__code">{{ facility.code }}</td>
                    <td>{{ facility.name }}</td>
                    <td>{{ facility.organizationName }}</td>
                    <td>{{ facilityTypeLabel(facility.type) }}</td>
                    <td>{{ facility.city || '—' }}</td>
                    <td>{{ facility.isActive ? 'Active' : 'Inactive' }}</td>
                  </tr>
                }
              }
            </tbody>
          </table>
        </div>

        @if (totalCount() > 0) {
          <div class="facility-list__pager">
            <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">Previous</gl-button>
            <span class="facility-list__pager-label">Page {{ pageNumber() }} of {{ totalPages() }}</span>
            <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">Next</gl-button>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './facility-list.page.scss',
})
export class FacilityListPage {
  private readonly facilityService = inject(FacilityService);
  private readonly organizationService = inject(OrganizationService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);

  protected readonly facilities = signal<Facility[]>([]);
  protected readonly organizations = signal<Organization[]>([]);
  protected readonly search = signal('');
  protected readonly organizationId = signal<string | null>(null);
  protected readonly loading = signal(false);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly totalPages = signal(1);

  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    this.organizationService.list(null, false, 1, 200).subscribe((page) => this.organizations.set([...page.items]));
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

  protected onOrganizationChange(value: string | null): void {
    this.organizationId.set(value);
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

  protected edit(facility: Facility): void {
    this.router.navigate(['/facilities', facility.id]);
  }

  protected facilityTypeLabel(typeName: string): string {
    return FACILITY_TYPES.find((t) => t.name === typeName)?.label ?? typeName;
  }

  private load(): void {
    this.loading.set(true);

    this.facilityService.list(this.organizationId(), this.search() || null, false, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.facilities.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.totalPages.set(Math.max(page.totalPages, 1));
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load facilities.');
        this.loading.set(false);
      },
    });
  }
}
