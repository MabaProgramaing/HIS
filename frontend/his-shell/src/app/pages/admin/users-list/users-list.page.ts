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
  type RoleSummary,
} from '@greenland/his-shared';

const PAGE_SIZE = 20;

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

  protected readonly columns: readonly DataTableColumn<AppUserSummary>[] = [
    { key: 'username', header: 'Username' },
    { key: 'name', header: 'Name', cell: (row) => `${row.firstName} ${row.lastName}` },
    { key: 'email', header: 'Email' },
    { key: 'roles', header: 'Roles', cell: (row) => row.roles.join(', ') || '—' },
    { key: 'isActive', header: 'Status', cell: (row) => (row.isActive ? 'Active' : 'Disabled') },
  ];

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

    this.usersService.list(this.pageIndex() + 1, PAGE_SIZE).subscribe({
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
