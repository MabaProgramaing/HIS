import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { toDataURL } from 'qrcode';
import {
  AccountService,
  AdminPageLayoutComponent,
  ButtonComponent,
  ConfirmDialogService,
  InputComponent,
  MfaService,
  SessionsService,
  ToastService,
  type AppError,
  type CurrentUserProfile,
  type Session,
} from '@greenland/his-shared';

type Step = 'loading' | 'overview' | 'setup-qr' | 'setup-recovery-codes' | 'disable-confirm';

@Component({
  selector: 'his-shell-security-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, DatePipe, AdminPageLayoutComponent, ButtonComponent, InputComponent],
  templateUrl: './security.page.html',
  styleUrl: './security.page.scss',
})
export class SecurityPage {
  private readonly fb = inject(FormBuilder);
  private readonly mfaService = inject(MfaService);
  private readonly accountService = inject(AccountService);
  private readonly sessionsService = inject(SessionsService);
  private readonly confirmDialog = inject(ConfirmDialogService);
  private readonly toast = inject(ToastService);

  protected readonly step = signal<Step>('loading');
  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly profile = signal<CurrentUserProfile | null>(null);
  protected readonly qrDataUrl = signal<string | null>(null);
  protected readonly setupSecret = signal<string | null>(null);
  protected readonly recoveryCodes = signal<readonly string[]>([]);

  protected readonly sessions = signal<readonly Session[]>([]);
  protected readonly revokingSessionId = signal<string | null>(null);

  protected readonly changePasswordSubmitting = signal(false);
  protected readonly changePasswordError = signal<string | null>(null);

  protected readonly enableForm = this.fb.nonNullable.group({
    code: ['', [Validators.required, Validators.minLength(6)]],
  });

  protected readonly disableForm = this.fb.nonNullable.group({
    currentPassword: ['', Validators.required],
  });

  protected readonly changePasswordForm = this.fb.nonNullable.group({
    currentPassword: ['', Validators.required],
    newPassword: ['', [Validators.required, Validators.minLength(8)]],
  });

  constructor() {
    this.loadProfile();
    this.loadSessions();
  }

  protected submitChangePassword(): void {
    if (this.changePasswordForm.invalid || this.changePasswordSubmitting()) {
      return;
    }

    this.changePasswordSubmitting.set(true);
    this.changePasswordError.set(null);
    const { currentPassword, newPassword } = this.changePasswordForm.getRawValue();

    this.accountService.changePassword(currentPassword, newPassword).subscribe({
      next: () => {
        this.changePasswordSubmitting.set(false);
        this.changePasswordForm.reset();
        this.toast.success('Password changed.');
      },
      error: (error: AppError) => {
        this.changePasswordSubmitting.set(false);
        this.changePasswordError.set(error.status === 401 ? 'Incorrect current password.' : error.detail);
      },
    });
  }

  protected async revokeSession(session: Session): Promise<void> {
    if (this.revokingSessionId()) {
      return;
    }

    const confirmed = await this.confirmDialog.confirm({
      title: 'Sign out session',
      message: 'This device will be signed out immediately.',
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.revokingSessionId.set(session.familyId);

    this.sessionsService.revoke(session.familyId).subscribe({
      next: () => {
        this.revokingSessionId.set(null);
        this.toast.success('Session revoked.');
        this.loadSessions();
      },
      error: (error: AppError) => {
        this.revokingSessionId.set(null);
        this.toast.error(error.detail);
      },
    });
  }

  private loadSessions(): void {
    this.sessionsService.list().subscribe((sessions) => this.sessions.set(sessions));
  }

  protected startSetup(): void {
    this.errorMessage.set(null);
    this.submitting.set(true);

    this.mfaService.setup().subscribe({
      next: async ({ secret, provisioningUri }) => {
        this.setupSecret.set(secret);
        this.qrDataUrl.set(await toDataURL(provisioningUri));
        this.submitting.set(false);
        this.step.set('setup-qr');
      },
      error: (error: AppError) => {
        this.submitting.set(false);
        this.errorMessage.set(error.detail);
      },
    });
  }

  protected confirmSetup(): void {
    if (this.enableForm.invalid || this.submitting()) {
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);

    this.mfaService.enable(this.enableForm.getRawValue().code).subscribe({
      next: ({ recoveryCodes }) => {
        this.recoveryCodes.set(recoveryCodes);
        this.submitting.set(false);
        this.step.set('setup-recovery-codes');
      },
      error: (error: AppError) => {
        this.submitting.set(false);
        this.errorMessage.set(error.status === 401 ? 'Invalid code. Try again.' : error.detail);
      },
    });
  }

  protected finishSetup(): void {
    this.recoveryCodes.set([]);
    this.setupSecret.set(null);
    this.qrDataUrl.set(null);
    this.enableForm.reset();
    this.toast.success('MFA is now enabled on your account.');
    this.loadProfile();
  }

  protected cancelSetup(): void {
    this.setupSecret.set(null);
    this.qrDataUrl.set(null);
    this.enableForm.reset();
    this.errorMessage.set(null);
    this.step.set('overview');
  }

  protected startDisable(): void {
    this.errorMessage.set(null);
    this.disableForm.reset();
    this.step.set('disable-confirm');
  }

  protected confirmDisable(): void {
    if (this.disableForm.invalid || this.submitting()) {
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);

    this.mfaService.disable(this.disableForm.getRawValue().currentPassword).subscribe({
      next: () => {
        this.submitting.set(false);
        this.disableForm.reset();
        this.toast.success('MFA has been disabled.');
        this.loadProfile();
      },
      error: (error: AppError) => {
        this.submitting.set(false);
        this.errorMessage.set(error.status === 401 ? 'Incorrect password.' : error.detail);
      },
    });
  }

  protected cancelDisable(): void {
    this.errorMessage.set(null);
    this.step.set('overview');
  }

  private loadProfile(): void {
    this.step.set('loading');

    this.mfaService.getMyProfile().subscribe({
      next: (profile) => {
        this.profile.set(profile);
        this.step.set('overview');
      },
      error: (error: AppError) => {
        this.errorMessage.set(error.detail);
        this.step.set('overview');
      },
    });
  }
}
