import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { CardModule } from 'primeng/card';
import { MessageModule } from 'primeng/message';
import {
  assertionCredentialToJson,
  AuthService,
  ButtonComponent,
  InputComponent,
  LogoComponent,
  toCredentialRequestOptions,
  WebAuthnService,
  type AppError,
} from '@greenland/his-shared';

@Component({
  selector: 'his-shell-login-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, ButtonComponent, InputComponent, LogoComponent, CardModule, MessageModule],
  templateUrl: './login.page.html',
  styleUrl: './login.page.scss',
})
export class LoginPage {
  private readonly fb = inject(FormBuilder);
  private readonly authService = inject(AuthService);
  private readonly webAuthnService = inject(WebAuthnService);
  private readonly route = inject(ActivatedRoute);

  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly mfaChallengeToken = signal<string | null>(null);
  protected readonly passkeySubmitting = signal(false);
  protected readonly webAuthnSupported = this.webAuthnService.isSupported;

  protected readonly form = this.fb.nonNullable.group({
    username: ['', Validators.required],
    password: ['', Validators.required],
  });

  protected readonly mfaForm = this.fb.nonNullable.group({
    code: ['', [Validators.required, Validators.minLength(6)]],
  });

  protected submit(): void {
    if (this.form.invalid || this.submitting()) {
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);

    const { username, password } = this.form.getRawValue();

    this.authService.login(username, password).subscribe({
      next: (result) => {
        if (result.status === 'mfa-required') {
          this.submitting.set(false);
          this.mfaChallengeToken.set(result.mfaChallengeToken);
          return;
        }

        this.redirectAfterLogin();
      },
      error: (error: AppError) => {
        this.submitting.set(false);
        this.errorMessage.set(error.status === 401 ? 'Invalid username or password.' : error.detail);
      },
    });
  }

  protected submitMfa(): void {
    const challengeToken = this.mfaChallengeToken();

    if (this.mfaForm.invalid || this.submitting() || !challengeToken) {
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);

    const { code } = this.mfaForm.getRawValue();

    this.authService.verifyMfa(challengeToken, code).subscribe({
      next: () => this.redirectAfterLogin(),
      error: (error: AppError) => {
        this.submitting.set(false);
        this.errorMessage.set(error.status === 401 ? 'Invalid code. Try again.' : error.detail);
        this.mfaForm.reset();
      },
    });
  }

  protected async loginWithPasskey(): Promise<void> {
    const username = this.form.controls.username.value;

    if (!username || this.passkeySubmitting()) {
      this.form.controls.username.markAsTouched();
      return;
    }

    this.passkeySubmitting.set(true);
    this.errorMessage.set(null);

    this.authService.beginPasskeyLogin(username).subscribe({
      next: async ({ challengeToken, optionsJson }) => {
        try {
          const credential = await navigator.credentials.get(toCredentialRequestOptions(JSON.parse(optionsJson)));

          if (!credential) {
            throw new Error('Passkey sign-in was cancelled.');
          }

          const assertionResponseJson = assertionCredentialToJson(credential as PublicKeyCredential);

          this.authService.completePasskeyLogin(challengeToken, assertionResponseJson).subscribe({
            next: () => this.redirectAfterLogin(),
            error: (error: AppError) => {
              this.passkeySubmitting.set(false);
              this.errorMessage.set(error.status === 401 ? 'Passkey sign-in failed.' : error.detail);
            },
          });
        } catch {
          this.passkeySubmitting.set(false);
          this.errorMessage.set('Passkey sign-in was cancelled.');
        }
      },
      error: () => {
        this.passkeySubmitting.set(false);
        this.errorMessage.set('No passkey is registered for this account.');
      },
    });
  }

  protected backToCredentials(): void {
    this.mfaChallengeToken.set(null);
    this.errorMessage.set(null);
    this.mfaForm.reset();
  }

  private redirectAfterLogin(): void {
    const returnUrl = this.route.snapshot.queryParamMap.get('returnUrl');
    window.location.href = returnUrl ?? '/';
  }
}
