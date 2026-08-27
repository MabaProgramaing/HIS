import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { FormsModule } from '@angular/forms';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { WORK_AUTHORIZATION_STATUSES, WorkAuthorization } from './work-authorization.models';
import { WorkAuthorizationService } from './work-authorization.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-work-authorization-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, RouterLink, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-list">
        <header class="contract-list__header">
          <h1>Work Authorizations</h1>
          <gl-button routerLink="/work-authorizations/new">+ New Work Authorization</gl-button>
        </header>

        <div class="contract-list__filters">
          <gl-input
            label="Search employee"
            placeholder="Name or employee number..."
            [ngModel]="employeeSearch()"
            (ngModelChange)="onEmployeeSearchChange($event)"
          />

          @if (employeeOptions().length > 0) {
            <label class="contract-list__field">
              Matches
              <select
                class="contract-list__select"
                [ngModel]="null"
                [ngModelOptions]="{ standalone: true }"
                (ngModelChange)="onEmployeeOptionSelected($event)"
              >
                <option [ngValue]="null">Select employee...</option>
                @for (e of employeeOptions(); track e.id) {
                  <option [ngValue]="e.id">{{ e.fullName }} ({{ e.employeeNumber }})</option>
                }
              </select>
            </label>
          }

          @if (selectedEmployeeLabel()) {
            <gl-button variant="secondary" (pressed)="clearEmployeeFilter()">
              Filtering: {{ selectedEmployeeLabel() }} (Clear)
            </gl-button>
          }

          <label class="contract-list__field">
            Status
            <select class="contract-list__select" [ngModel]="status()" (ngModelChange)="onStatusChange($event)">
              <option [ngValue]="null">All statuses</option>
              @for (s of statuses; track s) {
                <option [ngValue]="s">{{ s }}</option>
              }
            </select>
          </label>

          <gl-button variant="secondary" (pressed)="loadExpiring()">Show expiring (90 days)</gl-button>
          @if (showingExpiring()) {
            <gl-button variant="secondary" (pressed)="clearExpiring()">Clear</gl-button>
          }
        </div>

        <div class="contract-list__table-wrap">
          <table class="contract-list__table">
            <thead>
              <tr>
                <th>Employee</th>
                <th>Type</th>
                <th>Document #</th>
                <th>Issuing Authority</th>
                <th>Sponsor</th>
                <th>Expiration</th>
                <th>Version</th>
                <th>Status</th>
              </tr>
            </thead>
            <tbody>
              @if (loading()) {
                <tr><td colspan="8" class="contract-list__loading">Loading...</td></tr>
              } @else if (workAuthorizations().length === 0) {
                <tr><td colspan="8" class="contract-list__loading">No work authorizations found.</td></tr>
              } @else {
                @for (wa of workAuthorizations(); track wa.id) {
                  <tr (click)="open(wa)" class="contract-list__row">
                    <td>{{ wa.employeeName }} ({{ wa.employeeNumber }})</td>
                    <td>{{ wa.authorizationType }}</td>
                    <td class="contract-list__code">{{ wa.documentNumber }}</td>
                    <td>{{ wa.issuingAuthority }}</td>
                    <td>{{ wa.sponsorName ?? '—' }}</td>
                    <td>{{ wa.expirationDate ?? '—' }}</td>
                    <td>v{{ wa.version }}</td>
                    <td>
                      <span class="contract-list__status" [attr.data-status]="wa.status">{{ wa.status }}</span>
                    </td>
                  </tr>
                }
              }
            </tbody>
          </table>
        </div>

        @if (totalCount() > 0) {
          <div class="contract-list__pager">
            <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">Previous</gl-button>
            <span class="contract-list__pager-label">Page {{ pageNumber() }} of {{ totalPages() }}</span>
            <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">Next</gl-button>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../requisitions/requisition-list.page.scss',
})
export class WorkAuthorizationListPage {
  private readonly workAuthorizationService = inject(WorkAuthorizationService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);

  protected readonly statuses = WORK_AUTHORIZATION_STATUSES;
  protected readonly workAuthorizations = signal<WorkAuthorization[]>([]);
  protected readonly status = signal<string | null>(null);
  protected readonly loading = signal(false);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly totalPages = signal(1);
  protected readonly showingExpiring = signal(false);

  protected readonly employeeSearch = signal('');
  protected readonly employeeOptions = signal<Employee[]>([]);
  protected readonly selectedEmployeeId = signal<string | null>(null);
  protected readonly selectedEmployeeLabel = signal<string | null>(null);

  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    this.load();
  }

  protected onEmployeeSearchChange(value: string): void {
    this.employeeSearch.set(value);
    clearTimeout(this.searchDebounce);

    if (value.trim().length < 2) {
      this.employeeOptions.set([]);
      return;
    }

    this.searchDebounce = setTimeout(() => {
      this.employeeService.list(null, null, value.trim(), false, 1, 10).subscribe((page) => this.employeeOptions.set([...page.items]));
    }, 300);
  }

  protected onEmployeeOptionSelected(employeeId: string | null): void {
    if (!employeeId) {
      return;
    }

    const employee = this.employeeOptions().find((e) => e.id === employeeId);
    this.selectedEmployeeId.set(employeeId);
    this.selectedEmployeeLabel.set(employee ? `${employee.fullName} (${employee.employeeNumber})` : employeeId);
    this.employeeSearch.set('');
    this.employeeOptions.set([]);
    this.pageNumber.set(1);
    this.showingExpiring.set(false);
    this.load();
  }

  protected clearEmployeeFilter(): void {
    this.selectedEmployeeId.set(null);
    this.selectedEmployeeLabel.set(null);
    this.pageNumber.set(1);
    this.load();
  }

  protected onStatusChange(value: string | null): void {
    this.status.set(value);
    this.pageNumber.set(1);
    this.showingExpiring.set(false);
    this.load();
  }

  protected loadExpiring(): void {
    this.showingExpiring.set(true);
    this.pageNumber.set(1);
    this.loading.set(true);

    this.workAuthorizationService.expiring(90, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.workAuthorizations.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.totalPages.set(Math.max(page.totalPages, 1));
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load expiring work authorizations.');
        this.loading.set(false);
      },
    });
  }

  protected clearExpiring(): void {
    this.showingExpiring.set(false);
    this.pageNumber.set(1);
    this.load();
  }

  protected previousPage(): void {
    if (this.pageNumber() > 1) {
      this.pageNumber.update((page) => page - 1);

      if (this.showingExpiring()) {
        this.loadExpiring();
      } else {
        this.load();
      }
    }
  }

  protected nextPage(): void {
    if (this.pageNumber() < this.totalPages()) {
      this.pageNumber.update((page) => page + 1);

      if (this.showingExpiring()) {
        this.loadExpiring();
      } else {
        this.load();
      }
    }
  }

  protected open(wa: WorkAuthorization): void {
    this.router.navigate(['/work-authorizations', wa.id]);
  }

  private load(): void {
    this.loading.set(true);

    this.workAuthorizationService.list(this.selectedEmployeeId(), this.status(), true, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.workAuthorizations.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.totalPages.set(Math.max(page.totalPages, 1));
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load work authorizations.');
        this.loading.set(false);
      },
    });
  }
}
