import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { MessageModule } from 'primeng/message';
import {
  AdminPageLayoutComponent,
  ButtonComponent,
  ConfirmDialogService,
  InputComponent,
  RolesAdminService,
  ToastService,
  type AppError,
  type PermissionSummary,
  type RoleSummary,
} from '@greenland/his-shared';

const PROTECTED_ROLE_NAME = 'Administrator';

@Component({
  selector: 'his-shell-role-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ReactiveFormsModule,
    FormsModule,
    AdminPageLayoutComponent,
    ButtonComponent,
    InputComponent,
    CardModule,
    CheckboxModule,
    MessageModule,
  ],
  templateUrl: './role-detail.page.html',
  styleUrl: './role-detail.page.scss',
})
export class RoleDetailPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly fb = inject(FormBuilder);
  private readonly rolesService = inject(RolesAdminService);
  private readonly confirmDialog = inject(ConfirmDialogService);
  private readonly toast = inject(ToastService);

  private readonly roleId = this.route.snapshot.paramMap.get('id')!;

  protected readonly role = signal<RoleSummary | null>(null);
  protected readonly permissions = signal<readonly PermissionSummary[]>([]);
  protected readonly loading = signal(true);
  protected readonly saving = signal(false);
  protected readonly deleting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly isProtected = computed(() => this.role()?.name === PROTECTED_ROLE_NAME);

  protected readonly form = this.fb.nonNullable.group({
    name: ['', Validators.required],
    description: ['', Validators.required],
    permissionCodes: this.fb.nonNullable.control<readonly string[]>([], Validators.required),
  });

  protected readonly selectedPermissionCodes = computed(() => new Set(this.form.controls.permissionCodes.value));

  constructor() {
    this.loadRole();
    this.rolesService.listPermissions().subscribe((permissions) => this.permissions.set(permissions));
  }

  protected togglePermission(code: string): void {
    const current = this.form.controls.permissionCodes.value;
    const next = current.includes(code) ? current.filter((c) => c !== code) : [...current, code];
    this.form.controls.permissionCodes.setValue(next);
  }

  protected save(): void {
    if (this.form.invalid || this.saving()) {
      return;
    }

    this.saving.set(true);
    this.errorMessage.set(null);

    this.rolesService.update(this.roleId, this.form.getRawValue()).subscribe({
      next: () => {
        this.saving.set(false);
        this.toast.success('Role updated.');
        this.loadRole();
      },
      error: (error: AppError) => {
        this.saving.set(false);
        this.errorMessage.set(error.detail);
      },
    });
  }

  protected async delete(): Promise<void> {
    const role = this.role();

    if (!role || this.deleting()) {
      return;
    }

    const confirmed = await this.confirmDialog.confirm({
      title: 'Delete role',
      message: `Delete "${role.name}"? This cannot be undone.`,
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.deleting.set(true);

    this.rolesService.delete(this.roleId).subscribe({
      next: () => {
        this.toast.success('Role deleted.');
        void this.router.navigate(['/admin/roles']);
      },
      error: (error: AppError) => {
        this.deleting.set(false);
        this.toast.error(error.detail);
      },
    });
  }

  private loadRole(): void {
    this.loading.set(true);

    this.rolesService.getById(this.roleId).subscribe({
      next: (role) => {
        this.role.set(role);
        this.form.reset({
          name: role.name,
          description: role.description,
          permissionCodes: role.permissionCodes,
        });

        if (role.name === PROTECTED_ROLE_NAME) {
          this.form.disable();
        }

        this.loading.set(false);
      },
      error: (error: AppError) => {
        this.loading.set(false);
        this.toast.error(error.detail);
      },
    });
  }
}
