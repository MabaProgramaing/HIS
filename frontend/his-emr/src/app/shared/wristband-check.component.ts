import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

/**
 * Positive patient identification before a high-risk action (spec §85).
 *
 * "Right patient" is the first of the five rights, and a confirmation dialog only proves that
 * someone read a name off a screen. This asks for the identifier on the patient's own wristband
 * instead. A barcode scanner is a keyboard: it types the MRN and presses Enter, so scanning and
 * typing are the same input here and no scanner hardware is required for the check to work.
 *
 * It is deliberately not a hard block — a nurse can state that the band is absent or unreadable and
 * proceed, because a system that cannot be overridden at the bedside gets worked around instead. The
 * override is explicit and visible rather than silent.
 */
@Component({
  selector: 'his-emr-wristband-check',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, FormsModule],
  template: `
    @let patient = patientLabel() || ('emr.s.thisPatient' | translate);
    <div class="wristband" [class.wristband--verified]="verified()">
      <label class="wristband__field" [for]="inputId">
        {{ 'emr.s.scanOrTypeTheWristbandId' | translate }}
        <input
          [id]="inputId"
          type="text"
          class="wristband__input"
          autocomplete="off"
          [placeholder]="'emr.s.mrnValue' | translate: { mrn: expectedMrn() }"
          [ngModel]="entered()"
          (ngModelChange)="onInput($event)"
        />
      </label>

      @if (verified()) {
        <p class="wristband__result wristband__result--ok">✔ {{ 'emr.s.identityConfirmedAgainstWristband' | translate }}</p>
      } @else if (mismatch()) {
        <p class="wristband__result wristband__result--bad">
          ✖ {{ 'emr.s.wristbandMismatchStop' | translate: { patient: patient } }}
        </p>
      } @else {
        <p class="wristband__result">{{ 'emr.s.confirmingPatient' | translate: { patient: patient } }}</p>
      }

      @if (!verified()) {
        <button type="button" class="wristband__override" (click)="override()">
          {{ 'emr.s.noReadableWristbandConfirmAnotherWay' | translate }}
        </button>
      }
    </div>
  `,
})
export class WristbandCheckComponent {
  readonly expectedMrn = input.required<string>();
  readonly patientLabel = input<string>('');

  /** Emits true once identity is established, either by a matching scan or by an explicit override. */
  readonly verifiedChange = output<boolean>();

  protected readonly entered = signal('');
  protected readonly overridden = signal(false);
  protected readonly inputId = `wristband-${Math.random().toString(36).slice(2, 9)}`;

  protected readonly matches = computed(() => normalize(this.entered()) === normalize(this.expectedMrn()));
  protected readonly verified = computed(() => this.overridden() || (this.entered().length > 0 && this.matches()));
  protected readonly mismatch = computed(() => this.entered().length > 0 && !this.matches() && !this.overridden());

  protected onInput(value: string): void {
    this.entered.set(value);
    this.verifiedChange.emit(this.verified());
  }

  protected override(): void {
    this.overridden.set(true);
    this.verifiedChange.emit(true);
  }

  reset(): void {
    this.entered.set('');
    this.overridden.set(false);
    this.verifiedChange.emit(false);
  }
}

function normalize(value: string): string {
  return value.trim().toUpperCase();
}
