import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiClient, AppShellLayoutComponent, AuthService, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { Branch } from '../branches/branch.models';
import { BranchService } from '../branches/branch.service';
import { Company, CompanyService } from '../shared/company.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { BillingDataScope } from './data-scope.models';
import { DataScopeService } from './data-scope.service';

interface AppUserOption {
  id: string;
  username: string;
  email: string;
}

@Component({
  selector: 'his-billing-data-scope-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, BillingNavComponent, FormsModule, ButtonModule, CardModule, SelectModule, TableModule],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="ds-page">
        <header class="ds-page__header">
          <div>
            <h1>Data Scopes</h1>
            <p class="ds-page__subtitle">
              Restrict a user's own billing document lists (sales invoices, purchase invoices, journal entries,
              customer/supplier payments) to one branch and/or company (spec &sect;60 Data Scope Permissions --
              "User can view invoices BUT only for Hebron Branch"). A user with no assignment below is unrestricted.
              A user holding the cross-branch or cross-company permission is never restricted regardless of an
              assignment here.
            </p>
          </div>
        </header>

        <p-card header="Assign a scope">
          <div class="ds-page__row">
            <label class="ds-page__field">
              User
              <p-select
                [options]="users()"
                optionLabel="username"
                optionValue="id"
                [filter]="true"
                filterBy="username,email"
                placeholder="Select user..."
                [ngModel]="selectedUserId()"
                (ngModelChange)="selectedUserId.set($event)"
                [ngModelOptions]="{ standalone: true }"
              />
            </label>
            <label class="ds-page__field">
              Branch
              <p-select
                [options]="activeBranches()"
                optionLabel="code"
                optionValue="id"
                [showClear]="true"
                placeholder="(no branch restriction)"
                [ngModel]="selectedBranchId()"
                (ngModelChange)="selectedBranchId.set($event)"
                [ngModelOptions]="{ standalone: true }"
              />
            </label>
            <label class="ds-page__field">
              Company
              <p-select
                [options]="activeCompanies()"
                optionLabel="code"
                optionValue="id"
                [showClear]="true"
                placeholder="(no company restriction)"
                [ngModel]="selectedCompanyId()"
                (ngModelChange)="selectedCompanyId.set($event)"
                [ngModelOptions]="{ standalone: true }"
              />
            </label>
            <p-button label="Save" [disabled]="!selectedUserId() || !canManage()" (onClick)="save()" />
          </div>
        </p-card>

        <p-card header="Current assignments">
          @if (scopes().length === 0) {
            <div class="ds-page__empty">No data-scope restrictions are assigned -- every user sees every branch and company.</div>
          } @else {
            <p-table [value]="scopes()" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>User</th>
                  <th>Branch</th>
                  <th>Company</th>
                </tr>
              </ng-template>
              <ng-template #body let-s>
                <tr>
                  <td>{{ userLabel(s.userId) }}</td>
                  <td>{{ s.branchCode ? s.branchCode + ' -- ' + s.branchName : '(unrestricted)' }}</td>
                  <td>{{ s.companyCode ? s.companyCode + ' -- ' + s.companyName : '(unrestricted)' }}</td>
                </tr>
              </ng-template>
            </p-table>
          }
        </p-card>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './data-scope.page.scss',
})
export class DataScopePage {
  private readonly api = inject(ApiClient);
  private readonly dataScopeService = inject(DataScopeService);
  private readonly branchService = inject(BranchService);
  private readonly companyService = inject(CompanyService);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  protected readonly users = signal<AppUserOption[]>([]);
  protected readonly branches = signal<Branch[]>([]);
  protected readonly companies = signal<Company[]>([]);
  protected readonly scopes = signal<BillingDataScope[]>([]);

  protected readonly activeBranches = computed(() => this.branches().filter((b) => b.isActive));
  protected readonly activeCompanies = computed(() => this.companies().filter((c) => c.isActive));

  protected readonly selectedUserId = signal<string | null>(null);
  protected readonly selectedBranchId = signal<string | null>(null);
  protected readonly selectedCompanyId = signal<string | null>(null);

  constructor() {
    this.api
      .get<{ items: AppUserOption[] }>('/app-users', { pageNumber: 1, pageSize: 500 })
      .subscribe({ next: (page) => this.users.set(page.items), error: () => this.users.set([]) });
    this.branchService.list(true).subscribe((branches) => this.branches.set(branches));
    this.companyService.list(true).subscribe((companies) => this.companies.set(companies));
    this.loadScopes();
  }

  protected canManage(): boolean {
    return this.auth.currentUser()?.permissions.includes('billing:data-scope:manage') ?? false;
  }

  protected userLabel(userId: string): string {
    const user = this.users().find((u) => u.id === userId);
    return user ? `${user.username} (${user.email})` : userId;
  }

  protected save(): void {
    const userId = this.selectedUserId();
    if (!userId) {
      return;
    }

    this.dataScopeService.set(userId, { branchId: this.selectedBranchId(), companyId: this.selectedCompanyId() }).subscribe({
      next: () => {
        this.toast.success(`Data scope saved for ${this.userLabel(userId)}.`);
        this.loadScopes();
      },
      error: (err) => this.toast.error(err?.error?.detail ?? 'Failed to save the data scope.'),
    });
  }

  private loadScopes(): void {
    this.dataScopeService.list().subscribe({ next: (scopes) => this.scopes.set(scopes), error: () => this.scopes.set([]) });
  }
}
