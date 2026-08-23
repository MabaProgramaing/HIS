import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { AuthService, ButtonComponent, InputComponent, type AppError } from '@greenland/his-shared';

@Component({
  selector: 'his-shell-login-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, ButtonComponent, InputComponent],
  templateUrl: './login.page.html',
  styleUrl: './login.page.scss',
})
export class LoginPage {
  private readonly fb = inject(FormBuilder);
  private readonly authService = inject(AuthService);
  private readonly route = inject(ActivatedRoute);

  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly mfaChallengeToken = signal<string | null>(null);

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
