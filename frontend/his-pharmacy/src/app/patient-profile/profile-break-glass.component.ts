import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { MessageModule } from 'primeng/message';
import { TextareaModule } from 'primeng/textarea';
import { PharmacyGovernanceService } from '../governance/governance.service';
import { PharmacyLookupComponent } from '../shared/pharmacy-lookup.component';
import { PharmacyLookupItem } from '../shared/pharmacy-reference.service';

/** The server's floor for a reason a reviewer can read (`BreakGlassRules.MinimumReasonLength`). */
export const BREAK_GLASS_MINIMUM_REASON_LENGTH = 10;

/**
 * Break-glass on a medication profile (spec §47; HIS-099).
 *
 * <p>
 * A patient with no pharmacy order is somebody the pharmacist has no working relationship with, so the
 * server refuses the profile with <code>Pharmacy.BreakGlassRequired</code> until they say why. Before
 * this, the page showed its generic "could not load" with a retry that could never succeed. Now it
 * says what is going on and asks for the reason: coded where the hospital keeps a list, and always in
 * the pharmacist's own words, because the words are what the reviewer reads. The access is time-boxed
 * by the server and lands on the governance review list.
 * </p>
 */
@Component({
  selector: 'his-pharmacy-profile-break-glass',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonModule, FormsModule, MessageModule, PharmacyLookupComponent, TextareaModule, TranslatePipe],
  template: `
    <section class="break-glass" aria-labelledby="break-glass-title">
      <h1 id="break-glass-title"><i class="pi pi-lock" aria-hidden="true"></i> {{ 'profile.breakGlass.title' | translate }}</h1>
      <p-message severity="warn" [closable]="false">{{ 'profile.breakGlass.explanation' | translate }}</p-message>

      <his-pharmacy-lookup
        catalog="reason-break-glass"
        inputId="break-glass-reason-code"
        [label]="'profile.breakGlass.reasonCode' | translate"
        [(selected)]="reasonCode"
      />

      <label class="break-glass__field" for="break-glass-reason">
        <span>{{ 'profile.breakGlass.reason' | translate }} <span aria-hidden="true">*</span></span>
        <textarea
          id="break-glass-reason"
          pTextarea
          rows="3"
          maxlength="2000"
          [ngModel]="reason()"
          (ngModelChange)="reason.set($event)"
          [attr.aria-describedby]="'break-glass-reason-hint'"
        ></textarea>
        <small id="break-glass-reason-hint" class="break-glass__hint">
          {{ 'profile.breakGlass.reasonHint' | translate: { min: minimumLength } }}
        </small>
      </label>

      @if (error(); as message) {
        <p-message severity="error" [closable]="false">{{ message }}</p-message>
      }

      <div class="break-glass__actions">
        <p-button
          icon="pi pi-unlock"
          severity="danger"
          [label]="'profile.breakGlass.open' | translate"
          [loading]="saving()"
          [disabled]="!canOpen() || saving()"
          (onClick)="open()"
        />
      </div>
    </section>
  `,
  styles: `
    .break-glass {
      display: flex;
      flex-direction: column;
      gap: var(--gl-space-3);
      max-width: 40rem;
      padding: var(--gl-space-4);
      background: var(--gl-color-surface);
      border: 1px solid var(--gl-color-border);
      border-radius: var(--gl-radius-lg);

      h1 {
        display: flex;
        align-items: center;
        gap: var(--gl-space-2);
        margin: 0;
        font-size: var(--gl-font-size-lg);
      }
    }
    .break-glass__field {
      display: flex;
      flex-direction: column;
      gap: var(--gl-space-1);
      font-size: var(--gl-font-size-sm);
      font-weight: 600;

      textarea {
        width: 100%;
        font-weight: 400;
      }
    }
    .break-glass__hint {
      color: var(--gl-color-text-muted);
      font-weight: 400;
    }
    .break-glass__actions {
      display: flex;
      justify-content: flex-end;
    }
  `,
})
export class ProfileBreakGlassComponent {
  private readonly governance = inject(PharmacyGovernanceService);
  private readonly translate = inject(TranslateService);

  readonly patientId = input.required<string>();
  /** Emitted once the access is recorded; the page reads the profile again. */
  readonly opened = output<void>();

  protected readonly minimumLength = BREAK_GLASS_MINIMUM_REASON_LENGTH;
  protected readonly reasonCode = signal<PharmacyLookupItem | null>(null);
  protected readonly reason = signal('');
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly canOpen = computed(() => this.reason().trim().length >= BREAK_GLASS_MINIMUM_REASON_LENGTH);

  protected open(): void {
    if (!this.canOpen()) {
      return;
    }

    this.saving.set(true);
    this.error.set(null);

    this.governance.openBreakGlass(this.patientId(), this.reason().trim(), this.reasonCode()?.id ?? null).subscribe({
      next: () => {
        this.saving.set(false);
        this.opened.emit();
      },
      error: (error: { message?: string }) => {
        this.saving.set(false);
        this.error.set(error?.message || this.translate.instant('profile.breakGlass.error'));
      },
    });
  }
}
