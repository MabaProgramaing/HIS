import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import {
  AdminPageLayoutComponent,
  AppUsersAdminService,
  ButtonComponent,
  ConfirmDialogService,
  RolesAdminService,
  ToastService,
  type AppError,
  type AppUserSummary,
  type RoleSummary,
} from '@greenland/his-shared';

@Component({
  selector: 'his-shell-user-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AdminPageLayoutComponent, ButtonComponent],
  templateUrl: './user-detail.page.html',
  styleUrl: './user-detail.page.scss',
})
export class UserDetailPage {
  private readonly route = inject(ActivatedRoute);
  private readonly usersService = inject(AppUsersAdminService);
  private readonly rolesService = inject(RolesAdminService);
  private readonly confirmDialog = inject(ConfirmDialogService);
  private readonly toast = inject(ToastService);

  private readonly userId = this.route.snapshot.paramMap.get('id')!;

  protected readonly user = signal<AppUserSummary | null>(null);
  protected readonly allRoles = signal<readonly RoleSummary[]>([]);
  protected readonly loading = signal(true);
  protected readonly busy = signal(false);
  protected readonly selectedRoleToAdd = signal('');

  protected readonly assignableRoles = computed(() => {
    const assigned = new Set(this.user()?.roles ?? []);
    return this.allRoles().filter((role) => !assigned.has(role.name));
  });

  constructor() {
    this.loadUser();
    this.rolesService.list(1, 100).subscribe((page) => this.allRoles.set(page.items));
  }

  protected assignRole(): void {
    const roleName = this.selectedRoleToAdd();

    if (!roleName || this.busy()) {
      return;
    }

    this.busy.set(true);

    this.usersService.assignRole(this.userId, roleName).subscribe({
      next: () => {
        this.busy.set(false);
        this.selectedRoleToAdd.set('');
        this.toast.success(`Assigned "${roleName}".`);
        this.loadUser();
      },
      error: (error: AppError) => {
        this.busy.set(false);
        this.toast.error(error.detail);
      },
    });
  }

  protected async removeRole(roleName: string): Promise<void> {
    const role = this.allRoles().find((candidate) => candidate.name === roleName);

    if (!role || this.busy()) {
      return;
    }

    const confirmed = await this.confirmDialog.confirm({
      title: 'Remove role',
      message: `Remove "${roleName}" from this user?`,
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.busy.set(true);

    this.usersService.removeRole(this.userId, role.id).subscribe({
      next: () => {
        this.busy.set(false);
        this.toast.success(`Removed "${roleName}".`);
        this.loadUser();
      },
      error: (error: AppError) => {
        this.busy.set(false);
        this.toast.error(error.detail);
      },
    });
  }

  private loadUser(): void {
    this.loading.set(true);

    this.usersService.getById(this.userId).subscribe({
      next: (user) => {
        this.user.set(user);
        this.loading.set(false);
      },
      error: (error: AppError) => {
        this.loading.set(false);
        this.toast.error(error.detail);
      },
    });
  }
}
