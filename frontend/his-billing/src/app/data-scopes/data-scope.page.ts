import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  ApiClient, AppShellLayoutComponent, AuthService, DataTableComponent, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { SelectModule } from 'primeng/select';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
  imports: [AppShellLayoutComponent, BillingNavComponent, FormsModule, ButtonModule, CardModule, DataTableComponent, SelectModule, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="ds-page">
        <p-card [header]="'dataScopes.assignScope' | translate">
          <div class="ds-page__row">
            <label class="ds-page__field">
              {{ 'dataScopes.user' | translate }}
              <p-select
                [options]="users()"
                optionLabel="username"
                optionValue="id"
                [filter]="true"
                filterBy="username,email"
                [placeholder]="'dataScopes.selectUser' | translate"
                [ngModel]="selectedUserId()"
                (ngModelChange)="selectedUserId.set($event)"
                [ngModelOptions]="{ standalone: true }"
              />
            </label>
            <label class="ds-page__field">
              {{ 'common.branch' | translate }}
              <p-select
                [options]="activeBranches()"
                optionLabel="code"
                optionValue="id"
                [showClear]="true"
                [placeholder]="'dataScopes.noBranchRestriction' | translate"
                [ngModel]="selectedBranchId()"
                (ngModelChange)="selectedBranchId.set($event)"
                [ngModelOptions]="{ standalone: true }"
              />
            </label>
            <label class="ds-page__field">
              {{ 'dataScopes.company' | translate }}
              <p-select
                [options]="activeCompanies()"
                optionLabel="code"
                optionValue="id"
                [showClear]="true"
                [placeholder]="'dataScopes.noCompanyRestriction' | translate"
                [ngModel]="selectedCompanyId()"
                (ngModelChange)="selectedCompanyId.set($event)"
                [ngModelOptions]="{ standalone: true }"
              />
            </label>
            <p-button [label]="'common.save' | translate" [disabled]="!selectedUserId() || !canManage()" (onClick)="save()" />
          </div>
        </p-card>

        <gl-data-table
          [items]="scopes()"
          [columns]="columns()"
          [lazy]="false"
          [title]="'dataScopes.currentAssignments' | translate"
          [description]="'dataScopes.subtitle' | translate"
        />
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
  private readonly translate = inject(TranslateService);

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
      .get<{ items: AppUserOption[] }>('/app-users', { pageNumber: 1, pageSize: 200 })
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

  protected readonly columns = computed<DataTableColumn<BillingDataScope>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'user', header: this.translate.instant('dataScopes.user'), alwaysVisible: true, cell: (row) => this.userLabel(row.userId) },
      {
        key: 'branch',
        header: this.translate.instant('common.branch'),
        cell: (row) => (row.branchCode ? `${row.branchCode} -- ${row.branchName}` : this.translate.instant('dataScopes.unrestricted')),
      },
      {
        key: 'company',
        header: this.translate.instant('dataScopes.company'),
        cell: (row) => (row.companyCode ? `${row.companyCode} -- ${row.companyName}` : this.translate.instant('dataScopes.unrestricted')),
      },
    ];
  });

  protected save(): void {
    const userId = this.selectedUserId();
    if (!userId) {
      return;
    }

    this.dataScopeService.set(userId, { branchId: this.selectedBranchId(), companyId: this.selectedCompanyId() }).subscribe({
      next: () => {
        this.toast.success(this.translate.instant('dataScopes.toast.saved', { user: this.userLabel(userId) }));
        this.loadScopes();
      },
      error: (err) => this.toast.error(err?.error?.detail ?? this.translate.instant('dataScopes.toast.saveFailed')),
    });
  }

  private loadScopes(): void {
    this.dataScopeService.list().subscribe({ next: (scopes) => this.scopes.set(scopes), error: () => this.scopes.set([]) });
  }
}
