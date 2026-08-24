import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { FormsModule } from '@angular/forms';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Organization } from './organization.models';
import { OrganizationService } from './organization.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-organization-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, RouterLink, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="organization-list">
        <header class="organization-list__header">
          <h1>Organizations</h1>
          <gl-button routerLink="/organizations/new">+ New Organization</gl-button>
        </header>

        <div class="organization-list__search">
          <gl-input
            label="Search"
            placeholder="Search by code or name..."
            [ngModel]="search()"
            (ngModelChange)="onSearchChange($event)"
          />
        </div>

        <div class="organization-list__table-wrap">
          <table class="organization-list__table">
            <thead>
              <tr>
                <th>Code</th>
                <th>Name</th>
                <th>Legal Name</th>
                <th>Country</th>
                <th>Status</th>
              </tr>
            </thead>
            <tbody>
              @if (loading()) {
                <tr><td colspan="5" class="organization-list__loading">Loading...</td></tr>
              } @else if (organizations().length === 0) {
                <tr><td colspan="5" class="organization-list__loading">No organizations found.</td></tr>
              } @else {
                @for (org of organizations(); track org.id) {
                  <tr (click)="edit(org)" class="organization-list__row">
                    <td class="organization-list__code">{{ org.code }}</td>
                    <td>{{ org.name }}</td>
                    <td>{{ org.legalName || '—' }}</td>
                    <td>{{ org.country || '—' }}</td>
                    <td>{{ org.isActive ? 'Active' : 'Inactive' }}</td>
                  </tr>
                }
              }
            </tbody>
          </table>
        </div>

        @if (totalCount() > 0) {
          <div class="organization-list__pager">
            <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">Previous</gl-button>
            <span class="organization-list__pager-label">Page {{ pageNumber() }} of {{ totalPages() }}</span>
            <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">Next</gl-button>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './organization-list.page.scss',
})
export class OrganizationListPage {
  private readonly organizationService = inject(OrganizationService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);

  protected readonly organizations = signal<Organization[]>([]);
  protected readonly search = signal('');
  protected readonly loading = signal(false);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly totalPages = signal(1);

  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  constructor() {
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

  protected edit(org: Organization): void {
    this.router.navigate(['/organizations', org.id]);
  }

  private load(): void {
    this.loading.set(true);

    this.organizationService.list(this.search() || null, false, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.organizations.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.totalPages.set(Math.max(page.totalPages, 1));
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load organizations.');
        this.loading.set(false);
      },
    });
  }
}
