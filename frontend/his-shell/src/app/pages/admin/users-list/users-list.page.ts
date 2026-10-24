import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { MessageModule } from 'primeng/message';
import {
  AdminPageLayoutComponent,
  AppUsersAdminService,
  ButtonComponent,
  DataTableComponent,
  InputComponent,
  RolesAdminService,
  ToastService,
  type AppError,
  type AppUserSummary,
  type DataTableColumn,
  type RecordStatusFilter,
  type RoleSummary,
} from '@greenland/his-shared';

const PAGE_SIZE = 20;
const EXPORT_PAGE_SIZE = 200;

@Component({
  selector: 'his-shell-users-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ReactiveFormsModule,
    FormsModule,
    AdminPageLayoutComponent,
    ButtonComponent,
    InputComponent,
    DataTableComponent,
    CardModule,
    CheckboxModule,
    MessageModule,
  ],
  templateUrl: './users-list.page.html',
  styleUrl: './users-list.page.scss',
})
export class UsersListPage {
  private readonly fb = inject(FormBuilder);
  private readonly usersService = inject(AppUsersAdminService);
  private readonly rolesService = inject(RolesAdminService);
  private readonly toast = inject(ToastService);
  private readonly router = inject(Router);

  protected readonly users = signal<readonly AppUserSummary[]>([]);
  protected readonly totalCount = signal(0);
  protected readonly pageIndex = signal(0);
  protected readonly loading = signal(true);
  protected readonly showCreateForm = signal(false);
  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly availableRoles = signal<readonly RoleSummary[]>([]);

  protected readonly search = signal('');
  /** Users can't be soft-deleted today (only deactivated), so this never leaves 'ActiveOnly' in practice -- kept for symmetry with roles-list and the day a delete path is added. */
  protected readonly statusFilter = signal<RecordStatusFilter>('ActiveOnly');
  protected readonly columnFilters = signal<Record<string, string>>({});

  protected readonly columns: readonly DataTableColumn<AppUserSummary>[] = [
    { key: 'username', header: 'Username', alwaysVisible: true, filterable: true },
    { key: 'name', header: 'Name', cell: (row) => `${row.firstName} ${row.lastName}` },
    { key: 'email', header: 'Email', filterable: true },
    { key: 'roles', header: 'Roles', cell: (row) => row.roles.join(', ') || '—', filterable: true },
    {
      key: 'isActive',
      header: 'Status',
      cell: (row) => (row.isDeleted ? 'Deleted' : row.isActive ? 'Active' : 'Disabled'),
    },
  ];

  protected readonly exportRequest = computed(() => {
    const filters = this.columnFilters();

    return {
      path: '/app-users',
      params: {
        pageNumber: 1,
        pageSize: EXPORT_PAGE_SIZE,
        search: this.search() || undefined,
        deletedFilter: this.statusFilter(),
        usernameFilter: filters['username'] || undefined,
        emailFilter: filters['email'] || undefined,
        rolesFilter: filters['roles'] || undefined,
      },
      name: 'users',
    };
  });

  protected readonly form = this.fb.nonNullable.group({
    username: ['', Validators.required],
    password: ['', [Validators.required, Validators.minLength(8)]],
    firstName: ['', Validators.required],
    lastName: ['', Validators.required],
    email: ['', [Validators.required, Validators.email]],
    roleNames: this.fb.nonNullable.control<readonly string[]>([]),
  });

  protected readonly selectedRoleNames = computed(() => new Set(this.form.controls.roleNames.value));

  constructor() {
    this.loadUsers();
    this.rolesService.list(1, 100).subscribe((page) => this.availableRoles.set(page.items));
  }

  protected onPageChange(pageIndex: number): void {
    this.pageIndex.set(pageIndex);
    this.loadUsers();
  }

  protected onSearchChange(search: string): void {
    this.search.set(search);
    this.pageIndex.set(0);
    this.loadUsers();
  }

  protected onStatusFilterChange(statusFilter: RecordStatusFilter): void {
    this.statusFilter.set(statusFilter);
    this.pageIndex.set(0);
    this.loadUsers();
  }

  protected onColumnFiltersChange(columnFilters: Record<string, string>): void {
    this.columnFilters.set(columnFilters);
    this.pageIndex.set(0);
    this.loadUsers();
  }

  protected onRowClick(user: AppUserSummary): void {
    void this.router.navigate(['/admin/users', user.id]);
  }

  protected toggleCreateForm(): void {
    this.showCreateForm.update((value) => !value);
    this.errorMessage.set(null);
  }

  protected toggleRole(roleName: string): void {
    const current = this.form.controls.roleNames.value;
    const next = current.includes(roleName) ? current.filter((name) => name !== roleName) : [...current, roleName];
    this.form.controls.roleNames.setValue(next);
  }

  protected submit(): void {
    if (this.form.invalid || this.submitting()) {
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);

    this.usersService.create(this.form.getRawValue()).subscribe({
      next: () => {
        this.submitting.set(false);
        this.showCreateForm.set(false);
        this.form.reset({ roleNames: [] });
        this.toast.success('User created.');
        this.loadUsers();
      },
      error: (error: AppError) => {
        this.submitting.set(false);
        this.errorMessage.set(error.detail);
      },
    });
  }

  private loadUsers(): void {
    this.loading.set(true);

    const filters = this.columnFilters();

    this.usersService
      .list(this.pageIndex() + 1, PAGE_SIZE, this.search() || undefined, this.statusFilter(), {
        usernameFilter: filters['username'],
        emailFilter: filters['email'],
        rolesFilter: filters['roles'],
      })
      .subscribe({
        next: (page) => {
          this.users.set(page.items);
          this.totalCount.set(page.totalCount);
          this.loading.set(false);
        },
        error: (error: AppError) => {
          this.loading.set(false);
          this.errorMessage.set(error.detail);
        },
      });
  }
}
