import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { CardModule } from 'primeng/card';
import { MessageModule } from 'primeng/message';
import type { FieldOption } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, submitForm } from '@greenland/forms';
import type { FormDefinition, SubmissionTransport } from '@greenland/forms';
import {
  AdminPageLayoutComponent,
  AppUsersAdminService,
  ButtonComponent,
  DataTableComponent,
  RolesAdminService,
  ToastService,
  type AppError,
  type AppUserSummary,
  type CreateAppUserRequest,
  type DataTableColumn,
  type RecordStatusFilter,
  type RoleSummary,
} from '@greenland/his-shared';

const PAGE_SIZE = 20;
const EXPORT_PAGE_SIZE = 200;

const CREATE_USER_DEFINITION: FormDefinition = {
  id: 'create-app-user',
  fields: [
    { key: 'username', fieldType: 'text', label: 'Username', required: true, colSpan: 6 },
    {
      key: 'password',
      fieldType: 'text',
      label: 'Password',
      required: true,
      colSpan: 6,
      sensitive: true,
      validators: [Validators.minLength(8)],
      errorMessages: { minlength: 'Password must be at least 8 characters.' },
      props: { type: 'password' },
    },
    { key: 'firstName', fieldType: 'text', label: 'First name', required: true, colSpan: 6 },
    { key: 'lastName', fieldType: 'text', label: 'Last name', required: true, colSpan: 6 },
    {
      key: 'email',
      fieldType: 'text',
      label: 'Email',
      required: true,
      validators: [Validators.email],
      props: { type: 'email' },
    },
    { key: 'roleNames', fieldType: 'multi-select', label: 'Roles' },
  ],
};

@Component({
  selector: 'his-shell-users-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AdminPageLayoutComponent, ButtonComponent, DataTableComponent, DynamicFormComponent, CardModule, MessageModule],
  templateUrl: './users-list.page.html',
  styleUrl: './users-list.page.scss',
})
export class UsersListPage {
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

  /** Roles are selected by name, not id -- `CreateAppUserRequest.roleNames` is a list of role names, so the option id IS the role name. */
  protected readonly roleOptions = computed<readonly FieldOption[]>(() => this.availableRoles().map((role) => ({ id: role.name, label: role.name })));

  protected readonly formDefinition = computed<FormDefinition>(() => ({
    ...CREATE_USER_DEFINITION,
    fields: CREATE_USER_DEFINITION.fields.map((field) => (field.key === 'roleNames' ? { ...field, props: { options: this.roleOptions() } } : field)),
  }));

  protected readonly form = buildFormGroup(CREATE_USER_DEFINITION, { roleNames: [] });

  constructor() {
    // Registered here (not in the app's root providers) so this library's field components --
    // and the PrimeNG modules they pull in -- land in this already-lazy-loaded page's own chunk.
    registerDefaultFields(inject(FieldRegistryService));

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

  protected async submit(): Promise<void> {
    if (this.submitting()) {
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);

    const transport: SubmissionTransport<Record<string, unknown>, { id: string }> = {
      submit: (payload) => this.usersService.create(payload as unknown as CreateAppUserRequest),
    };

    const result = await submitForm(this.form, () => this.form.getRawValue() as Record<string, unknown>, transport);

    this.submitting.set(false);

    if (result.success) {
      this.showCreateForm.set(false);
      this.form.reset({ roleNames: [] });
      this.toast.success('User created.');
      this.loadUsers();
      return;
    }

    if (result.error !== 'validation') {
      this.errorMessage.set((result.error as AppError)?.detail ?? 'Something went wrong.');
    }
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
