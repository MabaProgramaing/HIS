import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import { FormsModule } from '@angular/forms';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee, EmployeeCredentialCompliance } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { CREDENTIAL_STATUSES, Credential } from './credential.models';
import { CredentialService } from './credential.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-credential-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, FormsModule, RouterLink, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-list">
        <header class="contract-list__header">
          <h1>Credentials</h1>
          <gl-button routerLink="/credentials/new">+ New Credential</gl-button>
        </header>

        <div class="contract-list__filters">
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

        <section style="display: flex; flex-direction: column; align-items: stretch; gap: var(--gl-space-3);">
          <h2 style="margin: 0; font-size: var(--gl-font-size-lg); font-weight: 700;">Credential Compliance Check</h2>
          <p style="margin: 0; color: var(--gl-color-text-muted); font-size: var(--gl-font-size-sm);">
            Cross-references an employee's job requirements (Business Rule Engine, category "Credentialing.RequiredForJob")
            against the credentials currently on file for them.
          </p>

          <div class="contract-list__filters">
            <label class="contract-list__field">
              Employee
              <select class="contract-list__select" [ngModel]="complianceEmployeeId()" (ngModelChange)="complianceEmployeeId.set($event)">
                <option [ngValue]="null">Select employee...</option>
                @for (e of employees(); track e.id) {
                  <option [ngValue]="e.id">{{ e.employeeNumber }} — {{ e.fullName }}</option>
                }
              </select>
            </label>
            <gl-button [loading]="complianceLoading()" [disabled]="!complianceEmployeeId()" (pressed)="checkCompliance()">
              Check Compliance
            </gl-button>
          </div>

          @if (compliance(); as c) {
            @if (c.requiredCredentials.length === 0) {
              <p style="margin: 0; color: var(--gl-color-text-muted); font-size: var(--gl-font-size-sm);">
                No credential requirements configured for {{ c.employeeName }}'s job ({{ c.jobCode }}).
              </p>
            } @else {
              <div class="contract-list__table-wrap">
                <table class="contract-list__table">
                  <thead>
                    <tr>
                      <th>Required Credential</th>
                      <th>Compliant</th>
                      <th>Gap Reason</th>
                      <th>Held Expiry</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (item of c.requiredCredentials; track item.credentialCategory) {
                      <tr>
                        <td>{{ item.credentialCategory }}</td>
                        <td>{{ item.isCompliant ? 'Yes' : 'No' }}</td>
                        <td>{{ item.gapReason ?? '—' }}</td>
                        <td>{{ item.heldCredentialExpiryDate ?? '—' }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          }
        </section>

        <div class="contract-list__table-wrap">
          <table class="contract-list__table">
            <thead>
              <tr>
                <th>Employee</th>
                <th>Category</th>
                <th>Number</th>
                <th>Issuer</th>
                <th>Expiry</th>
                <th>Version</th>
                <th>Status</th>
              </tr>
            </thead>
            <tbody>
              @if (loading()) {
                <tr><td colspan="7" class="contract-list__loading">Loading...</td></tr>
              } @else if (credentials().length === 0) {
                <tr><td colspan="7" class="contract-list__loading">No credentials found.</td></tr>
              } @else {
                @for (cred of credentials(); track cred.id) {
                  <tr (click)="edit(cred)" class="contract-list__row">
                    <td>{{ cred.employeeName }} ({{ cred.employeeNumber }})</td>
                    <td>{{ cred.category }}</td>
                    <td class="contract-list__code">{{ cred.credentialNumber }}</td>
                    <td>{{ cred.issuingAuthority }}</td>
                    <td>{{ cred.expiryDate ?? '—' }}</td>
                    <td>v{{ cred.version }}</td>
                    <td>
                      <span class="contract-list__status" [attr.data-status]="cred.status">{{ cred.status }}</span>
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
export class CredentialListPage {
  private readonly credentialService = inject(CredentialService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);

  protected readonly statuses = CREDENTIAL_STATUSES;
  protected readonly credentials = signal<Credential[]>([]);
  protected readonly status = signal<string | null>(null);
  protected readonly loading = signal(false);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly totalPages = signal(1);
  protected readonly showingExpiring = signal(false);

  protected readonly employees = signal<Employee[]>([]);
  protected readonly complianceEmployeeId = signal<string | null>(null);
  protected readonly compliance = signal<EmployeeCredentialCompliance | null>(null);
  protected readonly complianceLoading = signal(false);

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.load();
  }

  protected checkCompliance(): void {
    const employeeId = this.complianceEmployeeId();

    if (!employeeId) {
      return;
    }

    this.complianceLoading.set(true);

    this.employeeService.getCredentialCompliance(employeeId).subscribe({
      next: (result) => {
        this.compliance.set(result);
        this.complianceLoading.set(false);
      },
      error: (err) => {
        this.toastService.error(err?.title ?? 'Failed to check credential compliance.');
        this.complianceLoading.set(false);
      },
    });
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

    this.credentialService.expiring(90, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.credentials.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.totalPages.set(Math.max(page.totalPages, 1));
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load expiring credentials.');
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

  protected edit(cred: Credential): void {
    this.router.navigate(['/credentials', cred.id]);
  }

  private load(): void {
    this.loading.set(true);

    this.credentialService.list(null, null, this.status(), true, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.credentials.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.totalPages.set(Math.max(page.totalPages, 1));
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load credentials.');
        this.loading.set(false);
      },
    });
  }
}
