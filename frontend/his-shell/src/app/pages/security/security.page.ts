import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { toDataURL } from 'qrcode';
import { CardModule } from 'primeng/card';
import { MessageModule } from 'primeng/message';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import {
  AccountService,
  AdminPageLayoutComponent,
  AuthService,
  ButtonComponent,
  ConfirmDialogService,
  InputComponent,
  MfaService,
  SessionsService,
  ToastService,
  WebAuthnService,
  type AppError,
  type CurrentUserProfile,
  type Passkey,
  type Session,
} from '@greenland/his-shared';

/** "Active now" badge threshold -- otherwise a relative/absolute last-active time is shown instead. */
const ACTIVE_NOW_THRESHOLD_MS = 2 * 60 * 1000;

type Step = 'loading' | 'overview' | 'setup-qr' | 'setup-recovery-codes' | 'disable-confirm';

@Component({
  selector: 'his-shell-security-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ReactiveFormsModule,
    DatePipe,
    AdminPageLayoutComponent,
    ButtonComponent,
    InputComponent,
    CardModule,
    MessageModule,
    TabsModule,
    TagModule,
  ],
  templateUrl: './security.page.html',
  styleUrl: './security.page.scss',
})
export class SecurityPage {
  private readonly fb = inject(FormBuilder);
  private readonly mfaService = inject(MfaService);
  private readonly accountService = inject(AccountService);
  private readonly authService = inject(AuthService);
  private readonly sessionsService = inject(SessionsService);
  private readonly webAuthnService = inject(WebAuthnService);
  private readonly confirmDialog = inject(ConfirmDialogService);
  private readonly toast = inject(ToastService);

  protected readonly webAuthnSupported = this.webAuthnService.isSupported;

  protected readonly step = signal<Step>('loading');
  protected readonly activeTab = signal('mfa');
  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly profile = signal<CurrentUserProfile | null>(null);
  protected readonly qrDataUrl = signal<string | null>(null);
  protected readonly setupSecret = signal<string | null>(null);
  protected readonly recoveryCodes = signal<readonly string[]>([]);

  protected readonly sessions = signal<readonly Session[]>([]);
  protected readonly revokingSessionId = signal<string | null>(null);
  protected readonly markingCompromisedId = signal<string | null>(null);
  protected readonly revokingOthers = signal(false);
  protected readonly revokingAll = signal(false);

  protected readonly changePasswordSubmitting = signal(false);
  protected readonly changePasswordError = signal<string | null>(null);

  protected readonly passkeys = signal<readonly Passkey[]>([]);
  protected readonly registeringPasskey = signal(false);
  protected readonly deletingPasskeyId = signal<string | null>(null);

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

  protected readonly passkeyForm = this.fb.nonNullable.group({
    nickname: ['', Validators.required],
  });

  constructor() {
    this.loadProfile();
    this.loadSessions();

    if (this.webAuthnSupported) {
      this.loadPasskeys();
    }
  }

  protected registerPasskey(): void {
    if (this.passkeyForm.invalid || this.registeringPasskey()) {
      return;
    }

    this.registeringPasskey.set(true);
    const nickname = this.passkeyForm.getRawValue().nickname;

    this.webAuthnService.register(nickname).subscribe({
      next: () => {
        this.registeringPasskey.set(false);
        this.passkeyForm.reset();
        this.toast.success('Passkey added.');
        this.loadPasskeys();
      },
      error: (error: AppError | Error) => {
        this.registeringPasskey.set(false);
        this.toast.error('detail' in error ? error.detail : error.message);
      },
    });
  }

  protected async deletePasskey(passkey: Passkey): Promise<void> {
    if (this.deletingPasskeyId()) {
      return;
    }

    const confirmed = await this.confirmDialog.confirm({
      title: 'Remove passkey',
      message: `Remove "${passkey.nickname}"? You will no longer be able to sign in with it.`,
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.deletingPasskeyId.set(passkey.id);

    this.webAuthnService.delete(passkey.id).subscribe({
      next: () => {
        this.deletingPasskeyId.set(null);
        this.toast.success('Passkey removed.');
        this.loadPasskeys();
      },
      error: (error: AppError) => {
        this.deletingPasskeyId.set(null);
        this.toast.error(error.detail);
      },
    });
  }

  private loadPasskeys(): void {
    this.webAuthnService.list().subscribe((passkeys) => this.passkeys.set(passkeys));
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
      message: `Sign out "${this.deviceLabel(session)}"? This device will be signed out immediately.`,
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.revokingSessionId.set(session.id);

    this.sessionsService.revoke(session.id).subscribe({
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

  protected async revokeOtherSessions(): Promise<void> {
    if (this.revokingOthers()) {
      return;
    }

    const confirmed = await this.confirmDialog.confirm({
      title: 'Sign out all other sessions',
      message: 'Every other device currently signed in to your account will be signed out. This device stays signed in.',
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.revokingOthers.set(true);

    this.sessionsService.revokeOthers().subscribe({
      next: () => {
        this.revokingOthers.set(false);
        this.toast.success('Signed out of all other sessions.');
        this.loadSessions();
      },
      error: (error: AppError) => {
        this.revokingOthers.set(false);
        this.toast.error(error.detail);
      },
    });
  }

  protected async signOutEverywhere(): Promise<void> {
    if (this.revokingAll()) {
      return;
    }

    const confirmed = await this.confirmDialog.confirm({
      title: 'Sign out everywhere',
      message: 'This will sign out every device, including this one. You will need to sign in again.',
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.revokingAll.set(true);

    this.sessionsService.revokeAll().subscribe({
      next: () => {
        // The server already revoked and cleared this session's own cookies -- logout() here just
        // syncs local/in-memory state and other open tabs (BroadcastChannel) before redirecting.
        this.authService.logout().subscribe(() => this.authService.redirectToLogin());
      },
      error: (error: AppError) => {
        this.revokingAll.set(false);
        this.toast.error(error.detail);
      },
    });
  }

  protected async markCompromised(session: Session): Promise<void> {
    if (this.markingCompromisedId()) {
      return;
    }

    const confirmed = await this.confirmDialog.confirm({
      title: "This wasn't me",
      message: `"${this.deviceLabel(session)}" will be marked compromised and signed out immediately.`,
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.markingCompromisedId.set(session.id);

    this.sessionsService.markCompromised(session.id).subscribe({
      next: () => {
        this.markingCompromisedId.set(null);
        this.toast.success('Session marked compromised and signed out.');
        this.loadSessions();
      },
      error: (error: AppError) => {
        this.markingCompromisedId.set(null);
        this.toast.error(error.detail);
      },
    });
  }

  protected onTabChange(value: string | number | undefined): void {
    if (value !== undefined) {
      this.activeTab.set(String(value));
    }
  }

  protected deviceLabel(session: Session): string {
    const browser = session.device.browser ?? 'Unknown browser';
    const os = session.device.operatingSystem;
    return os ? `${browser} on ${os}` : browser;
  }

  protected isActiveNow(session: Session): boolean {
    return Date.now() - new Date(session.lastSeenAt).getTime() <= ACTIVE_NOW_THRESHOLD_MS;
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
