import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { MessageModule } from 'primeng/message';
import {
  AdminPageLayoutComponent,
  ButtonComponent,
  DataTableComponent,
  InputComponent,
  RolesAdminService,
  ToastService,
  type AppError,
  type DataTableColumn,
  type PermissionSummary,
  type RoleSummary,
} from '@greenland/his-shared';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-shell-roles-list-page',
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
  templateUrl: './roles-list.page.html',
  styleUrl: './roles-list.page.scss',
})
export class RolesListPage {
  private readonly fb = inject(FormBuilder);
  private readonly rolesService = inject(RolesAdminService);
  private readonly toast = inject(ToastService);
  private readonly router = inject(Router);

  protected readonly roles = signal<readonly RoleSummary[]>([]);
  protected readonly totalCount = signal(0);
  protected readonly pageIndex = signal(0);
  protected readonly loading = signal(true);
  protected readonly showCreateForm = signal(false);
  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly permissions = signal<readonly PermissionSummary[]>([]);

  protected readonly columns: readonly DataTableColumn<RoleSummary>[] = [
    { key: 'name', header: 'Name' },
    { key: 'description', header: 'Description' },
    { key: 'permissionCodes', header: 'Permissions', cell: (row) => `${row.permissionCodes.length} granted` },
  ];

  protected readonly form = this.fb.nonNullable.group({
    name: ['', Validators.required],
    description: ['', Validators.required],
    permissionCodes: this.fb.nonNullable.control<readonly string[]>([], Validators.required),
  });

  protected readonly selectedPermissionCodes = computed(() => new Set(this.form.controls.permissionCodes.value));

  constructor() {
    this.loadRoles();
    this.rolesService.listPermissions().subscribe((permissions) => this.permissions.set(permissions));
  }

  protected onPageChange(pageIndex: number): void {
    this.pageIndex.set(pageIndex);
    this.loadRoles();
  }

  protected onRowClick(role: RoleSummary): void {
    void this.router.navigate(['/admin/roles', role.id]);
  }

  protected toggleCreateForm(): void {
    this.showCreateForm.update((value) => !value);
    this.errorMessage.set(null);
  }

  protected togglePermission(code: string): void {
    const current = this.form.controls.permissionCodes.value;
    const next = current.includes(code) ? current.filter((c) => c !== code) : [...current, code];
    this.form.controls.permissionCodes.setValue(next);
  }

  protected submit(): void {
    if (this.form.invalid || this.submitting()) {
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);

    this.rolesService.create(this.form.getRawValue()).subscribe({
      next: () => {
        this.submitting.set(false);
        this.showCreateForm.set(false);
        this.form.reset({ permissionCodes: [] });
        this.toast.success('Role created.');
        this.loadRoles();
      },
      error: (error: AppError) => {
        this.submitting.set(false);
        this.errorMessage.set(error.detail);
      },
    });
  }

  private loadRoles(): void {
    this.loading.set(true);

    this.rolesService.list(this.pageIndex() + 1, PAGE_SIZE).subscribe({
      next: (page) => {
        this.roles.set(page.items);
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
