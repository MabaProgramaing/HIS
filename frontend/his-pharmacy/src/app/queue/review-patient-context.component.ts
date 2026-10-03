import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { MessageModule } from 'primeng/message';
import { TagModule } from 'primeng/tag';
import { AllergyClarification } from '../cds/cds.models';
import { PHARMACY_ALERT_EVENTS } from '../shared/pharmacy-alerts.service';
import { NotifyIndicatorComponent } from '../shared/notify-indicator.component';
import { VerificationContext } from './queue.models';

/**
 * Who the patient is and what about them should stop a pharmacist: the flags on the medicine, the
 * look-alike siblings, the active allergies and what else they are already taking.
 *
 * Read-only, and the first panel lifted out of `order-review.page.ts` -- 2,585 lines in one
 * component, which is the file nobody can review in one sitting. Nothing here decides anything:
 * every value is rendered from the verification context the page already holds, so the extraction
 * cannot change what a pharmacist is told. The panels that do decide -- dose safety, decision
 * support, the dispense panel -- are deliberately left where they are until each has the test
 * coverage to move safely.
 */
@Component({
  selector: 'his-pharmacy-review-patient-context',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TagModule, MessageModule, TranslatePipe, NotifyIndicatorComponent],
  template: `
    <section class="review__section">
      <h2>{{ 'review.patientContext' | translate }}</h2>
      <div class="review__grid">
        <div>
          <span class="review__label">{{ 'queue.patient' | translate }}</span>
          <div>{{ context().patientName }} · {{ context().patientMrn }}</div>
        </div>
        <div>
          <span class="review__label">{{ 'review.dateOfBirth' | translate }}</span>
          <div>{{ context().dateOfBirth || '—' }}</div>
        </div>
        <div>
          <span class="review__label">{{ 'formulary.status' | translate }}</span>
          <div>
            @if (context().formularyStatus) {
              <p-tag [value]="'formulary.statuses.' + context().formularyStatus | translate" />
            } @else {
              {{ 'formulary.noDecision' | translate }}
            }
          </div>
        </div>
      </div>

      <div class="review__flags">
        @if (context().isControlled) {
          <p-tag severity="danger" [value]="'medications.flags.controlled' | translate" />
        }
        @if (context().isHighAlert) {
          <p-tag severity="warn" [value]="'medications.flags.highAlert' | translate" />
        }
        @if (context().isHazardous) {
          <p-tag severity="warn" [value]="'medications.flags.hazardous' | translate" />
        }
        @if (context().requiresRenalAdjustment) {
          <p-tag severity="info" [value]="'review.renalAdjustment' | translate" />
        }
        @if (context().requiresHepaticAdjustment) {
          <p-tag severity="info" [value]="'review.hepaticAdjustment' | translate" />
        }
        @if (showAntimicrobialLevel()) {
          <p-tag
            severity="warn"
            [value]="'medications.antimicrobialLevels.' + context().antimicrobialLevel | translate"
          />
          @if (isRestricted()) {
            <!-- Stewardship was told when the order arrived; this is who (HIS-057). -->
            <his-pharmacy-notify-indicator
              [eventType]="restrictedAntimicrobialEvent"
              [pharmacyLocationId]="pharmacyLocationId()"
            />
          }
        }
      </div>

      @if (context().lasaSiblings.length) {
        <p-message severity="warn" [closable]="false">
          {{ 'review.lasaWarning' | translate }}: {{ context().lasaSiblings.join(', ') }}
        </p-message>
      }

      @if (context().activeAllergies.length) {
        <p-message severity="warn" [closable]="false">
          {{ 'review.allergies' | translate }}: {{ context().activeAllergies.join(', ') }}
        </p-message>

        @for (clarification of allergyClarifications(); track clarification.id) {
          <p class="review__meta">
            {{ 'cds.allergyAsked' | translate }}: {{ clarification.allergen }} ·
            {{ 'queue.statuses.' + clarification.status | translate }}
            @if (clarification.response) {
              — {{ clarification.response }}
            }
          </p>
        }
      } @else {
        <p class="review__meta">{{ 'review.noKnownAllergies' | translate }}</p>
      }

      @if (context().otherActiveMedications.length) {
        <div>
          <span class="review__label">{{ 'review.otherMedications' | translate }}</span>
          <ul class="review__list">
            @for (medication of context().otherActiveMedications; track medication) {
              <li>{{ medication }}</li>
            }
          </ul>
        </div>
      }
    </section>
  `,
  styleUrl: './order-review.page.scss',
})
export class ReviewPatientContextComponent {
  readonly context = input.required<VerificationContext>();
  readonly allergyClarifications = input<readonly AllergyClarification[]>([]);
  readonly pharmacyLocationId = input<string | null>(null);

  protected readonly restrictedAntimicrobialEvent = PHARMACY_ALERT_EVENTS.restrictedAntimicrobialRequested;

  /** Not every medicine is an antimicrobial, and an unrestricted one is not worth a badge. */
  protected showAntimicrobialLevel(): boolean {
    const level = this.context().antimicrobialLevel;
    return level !== 'NotAntimicrobial' && level !== 'Unrestricted';
  }

  protected isRestricted(): boolean {
    const level = this.context().antimicrobialLevel;
    return level === 'Restricted' || level === 'ApprovalRequired';
  }
}
