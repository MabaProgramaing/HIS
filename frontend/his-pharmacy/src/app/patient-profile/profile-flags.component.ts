import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { MessageModule } from 'primeng/message';
import { TagModule } from 'primeng/tag';
import { ProfileFlags } from './patient-profile.models';
import { alertSeverity } from './profile-tone';

/**
 * The pinned flags: what must be read before anything is touched (HIS-127, extracted by HIS-172).
 *
 * <p>
 * <b>An absent flag says so rather than vanishing.</b> A card reading "none" is evidence the system
 * looked; a card that is not there is indistinguishable from a card nobody rendered, and on an allergy
 * that difference is the whole point.
 * </p>
 *
 * <p>
 * <b>`decisionSupportUnavailable` is shown as a warning, not as an empty list.</b> "No alerts" and "we
 * could not ask" are different answers and the second one must never be printed as the first.
 * </p>
 */
@Component({
  selector: 'his-pharmacy-profile-flags',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MessageModule, TagModule, TranslatePipe],
  template: `
    <section class="flags" aria-labelledby="profile-flags-title">
      <h2 class="flags__title" id="profile-flags-title">{{ 'profile.flags.title' | translate }}</h2>

      @if (flags().decisionSupportUnavailable) {
        <p-message severity="warn" [closable]="false">{{ 'profile.flags.cdsUnavailable' | translate }}</p-message>
      }

      <div class="flags__grid">
        <div class="flags__card" [class.flags__card--hot]="flags().activeAllergies.length">
          <span class="flags__label">
            <i class="pi pi-exclamation-triangle" aria-hidden="true"></i> {{ 'profile.flags.allergies' | translate }}
          </span>
          @if (flags().activeAllergies.length) {
            <ul class="flags__list">
              @for (a of flags().activeAllergies; track a) {
                <li>{{ a }}</li>
              }
            </ul>
          } @else {
            <span class="flags__muted">{{ 'profile.flags.none' | translate }}</span>
          }
        </div>

        <div class="flags__card" [class.flags__card--hot]="flags().activeAlerts.length">
          <span class="flags__label">
            <i class="pi pi-bolt" aria-hidden="true"></i> {{ 'profile.flags.alerts' | translate }}
          </span>
          @if (flags().activeAlerts.length) {
            <ul class="flags__list">
              @for (a of flags().activeAlerts; track a.id) {
                <li>
                  <p-tag [severity]="tone(a.severity)" [value]="a.severity" />
                  {{ a.message }}
                  @if (a.recommendation) {
                    <span class="flags__muted">— {{ a.recommendation }}</span>
                  }
                </li>
              }
            </ul>
          } @else {
            <span class="flags__muted">{{ 'profile.flags.none' | translate }}</span>
          }
        </div>

        <div
          class="flags__card"
          [class.flags__card--hot]="
            flags().highAlertMedications.length ||
            flags().controlledMedications.length ||
            flags().restrictedAntimicrobials.length
          "
        >
          <span class="flags__label">
            <i class="pi pi-shield" aria-hidden="true"></i> {{ 'profile.flags.medications' | translate }}
          </span>
          <div class="flags__tags">
            @for (m of flags().highAlertMedications; track m) {
              <p-tag severity="warn" [value]="('medications.flags.highAlert' | translate) + ': ' + m" />
            }
            @for (m of flags().controlledMedications; track m) {
              <p-tag severity="danger" [value]="('medications.flags.controlled' | translate) + ': ' + m" />
            }
            @for (m of flags().restrictedAntimicrobials; track m) {
              <p-tag severity="info" [value]="('profile.flags.restricted' | translate) + ': ' + m" />
            }
            @if (
              !flags().highAlertMedications.length &&
              !flags().controlledMedications.length &&
              !flags().restrictedAntimicrobials.length
            ) {
              <span class="flags__muted">{{ 'profile.flags.none' | translate }}</span>
            }
          </div>
        </div>
      </div>
    </section>
  `,
  styleUrl: './profile-flags.component.scss',
})
export class ProfileFlagsComponent {
  readonly flags = input.required<ProfileFlags>();

  protected readonly tone = alertSeverity;
}
