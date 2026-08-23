import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { CardModule } from 'primeng/card';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import {
  AdminPageLayoutComponent,
  AppUsersAdminService,
  ButtonComponent,
  ConfirmDialogService,
  InputComponent,
  RolesAdminService,
  ToastService,
  type AppError,
  type AppUserSummary,
  type RoleSummary,
} from '@greenland/his-shared';

@Component({
  selector: 'his-shell-user-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ReactiveFormsModule,
    FormsModule,
    AdminPageLayoutComponent,
    ButtonComponent,
    InputComponent,
    CardModule,
    SelectModule,
    TagModule,
  ],
  templateUrl: './user-detail.page.html',
  styleUrl: './user-detail.page.scss',
})
export class UserDetailPage {
  private readonly route = inject(ActivatedRoute);
  private readonly fb = inject(FormBuilder);
  private readonly usersService = inject(AppUsersAdminService);
  private readonly rolesService = inject(RolesAdminService);
  private readonly confirmDialog = inject(ConfirmDialogService);
  private readonly toast = inject(ToastService);

  private readonly userId = this.route.snapshot.paramMap.get('id')!;

  protected readonly user = signal<AppUserSummary | null>(null);
  protected readonly allRoles = signal<readonly RoleSummary[]>([]);
  protected readonly loading = signal(true);
  protected readonly busy = signal(false);
  protected readonly savingProfile = signal(false);
  protected readonly selectedRoleToAdd = signal('');

  protected readonly assignableRoles = computed(() => {
    const assigned = new Set(this.user()?.roles ?? []);
    return this.allRoles().filter((role) => !assigned.has(role.name));
  });

  protected readonly profileForm = this.fb.nonNullable.group({
    firstName: ['', Validators.required],
    lastName: ['', Validators.required],
    email: ['', [Validators.required, Validators.email]],
    phoneNumber: [''],
  });

  constructor() {
    this.loadUser();
    this.rolesService.list(1, 100).subscribe((page) => this.allRoles.set(page.items));
  }

  protected saveProfile(): void {
    if (this.profileForm.invalid || this.savingProfile()) {
      return;
    }

    this.savingProfile.set(true);
    const { firstName, lastName, email, phoneNumber } = this.profileForm.getRawValue();

    this.usersService.update(this.userId, { firstName, lastName, email, phoneNumber: phoneNumber || undefined }).subscribe({
      next: () => {
        this.savingProfile.set(false);
        this.toast.success('Profile updated.');
        this.loadUser();
      },
      error: (error: AppError) => {
        this.savingProfile.set(false);
        this.toast.error(error.detail);
      },
    });
  }

  protected async toggleActiveStatus(): Promise<void> {
    const user = this.user();

    if (!user || this.busy()) {
      return;
    }

    const nextActive = !user.isActive;

    if (!nextActive) {
      const confirmed = await this.confirmDialog.confirm({
        title: 'Deactivate user',
        message: `Deactivate "${user.username}"? They will no longer be able to log in.`,
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.busy.set(true);

    this.usersService.setActiveStatus(this.userId, nextActive).subscribe({
      next: () => {
        this.busy.set(false);
        this.toast.success(nextActive ? 'User activated.' : 'User deactivated.');
        this.loadUser();
      },
      error: (error: AppError) => {
        this.busy.set(false);
        this.toast.error(error.detail);
      },
    });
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
        this.profileForm.reset({
          firstName: user.firstName,
          lastName: user.lastName,
          email: user.email,
          phoneNumber: user.phoneNumber ?? '',
        });
        this.loading.set(false);
      },
      error: (error: AppError) => {
        this.loading.set(false);
        this.toast.error(error.detail);
      },
    });
  }
}
