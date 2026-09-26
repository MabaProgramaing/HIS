import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { TagModule } from 'primeng/tag';
import { DischargePlan, progressLabel, statusTone } from '../discharge/discharge.models';
import { OutpatientPrescription } from '../outpatient/outpatient.models';
import { ReconciliationReview, actionTone } from '../reconciliation/reconciliation.models';

/**
 * Supply and decisions across care transitions: outpatient refills, reconciliation reviews and
 * take-home supply (spec §13, §29, §30; HIS-083 and HIS-095, extracted by HIS-172).
 *
 * <p>
 * <b>One component for three panels, because they are one question asked three times.</b> Each is a
 * list of tagged rows in the same shape, each appears only when it has something in it, and they sit in
 * the same column answering "what has this patient been given, and what was decided" at admission, in
 * clinic and on the way out. Three components would have meant three copies of the list stylesheet for
 * three sections a reader always sees together.
 * </p>
 *
 * <p>
 * Each panel is absent rather than empty when its list is: unlike the pinned flags above, where "none"
 * is the answer a pharmacist needs, a patient with no outpatient prescriptions is not being told
 * anything by an empty outpatient card.
 * </p>
 */
@Component({
  selector: 'his-pharmacy-profile-supply-panels',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonModule, DatePipe, RouterLink, TagModule, TranslatePipe],
  template: `
    @if (prescriptions().length) {
      <section class="supply" aria-labelledby="profile-refills-title">
        <h2 class="supply__title" id="profile-refills-title">
          {{ 'profile.refills.title' | translate }} ({{ prescriptions().length }})
        </h2>
        <ul class="supply__list">
          @for (prescription of prescriptions(); track prescription.id) {
            <li class="supply__row">
              <span class="supply__lead">{{ prescription.medicationDisplay }}</span>
              <p-tag
                [severity]="prescription.fillsRemaining > 0 ? 'info' : 'secondary'"
                [value]="prescription.fillsUsed + ' / ' + prescription.fillsAllowed"
              />
              <p-tag severity="secondary" [value]="'outpatient.statuses.' + prescription.status | translate" />
              @if (prescription.isExternal) {
                <p-tag severity="warn" [value]="'outpatient.external' | translate" />
              }
              <span class="supply__muted">
                {{ 'outpatient.validity' | translate }}: {{ prescription.validFrom }} → {{ prescription.validUntil }}
                @if (prescription.earliestNextFill) {
                  · {{ 'outpatient.earliestNextFill' | translate }} {{ prescription.earliestNextFill | date: 'short' }}
                }
                @if (prescription.lastFilledAt) {
                  · {{ 'outpatient.filledAt' | translate }} {{ prescription.lastFilledAt | date: 'short' }}
                }
              </span>
              <p-button
                size="small"
                [text]="true"
                icon="pi pi-external-link"
                [label]="'profile.pending.openInQueue' | translate"
                [routerLink]="['/queue', prescription.pharmacyOrderId]"
              />
            </li>
          }
        </ul>
      </section>
    }

    @if (reconciliations().length) {
      <section class="supply" aria-labelledby="profile-recon-title">
        <h2 class="supply__title" id="profile-recon-title">
          {{ 'profile.reconciliationTitle' | translate }} ({{ reconciliations().length }})
        </h2>
        <ul class="supply__list">
          @for (review of reconciliations(); track review.id) {
            <li class="supply__row">
              <span class="supply__lead">{{ 'medRec.transitions.' + review.transitionType | translate }}</span>
              <p-tag
                [severity]="review.status === 'Completed' ? 'success' : 'secondary'"
                [value]="'medRec.' + (review.status === 'Completed' ? 'completed' : 'blocked') | translate"
              />
              @if (review.openDiscrepancyCount > 0) {
                <p-tag
                  severity="danger"
                  [value]="'medRec.openDiscrepancies' | translate: { count: review.openDiscrepancyCount }"
                />
              }
              @if (review.historySource) {
                <span class="supply__muted">
                  {{ 'medRec.sources.' + review.historySource | translate }}
                  @if (review.historyConfidence) {
                    · {{ 'medRec.confidences.' + review.historyConfidence | translate }}
                  }
                </span>
              }
              @for (item of review.items; track item.id) {
                <p-tag
                  [severity]="reconciliationTone(item.action)"
                  [value]="item.medicationDisplay + ' · ' + ('medRec.actions.' + item.action | translate)"
                />
              }
            </li>
          }
        </ul>
      </section>
    }

    @if (dischargePlans().length) {
      <section class="supply" aria-labelledby="profile-discharge-title">
        <h2 class="supply__title" id="profile-discharge-title">
          {{ 'profile.dischargeTitle' | translate }} ({{ dischargePlans().length }})
        </h2>
        <ul class="supply__list">
          @for (plan of dischargePlans(); track plan.id) {
            <li class="supply__row">
              <p-tag [severity]="dischargeTone(plan.status)" [value]="'discharge.statuses.' + plan.status | translate" />
              <p-tag severity="secondary" [value]="dischargeProgress(plan)" />
              <span class="supply__muted">
                {{ plan.startedAt | date: 'short' }}
                @if (plan.readyAt) {
                  · {{ plan.readyAt | date: 'short' }}
                }
              </span>
              @for (line of plan.lines; track line.id) {
                <p-tag
                  [severity]="line.isSupplied ? 'success' : 'warn'"
                  [value]="line.medicationDisplay + ' ×' + line.quantityToSupply"
                />
              }
            </li>
          }
        </ul>
      </section>
    }
  `,
  styleUrl: './profile-supply-panels.component.scss',
})
export class ProfileSupplyPanelsComponent {
  readonly prescriptions = input.required<OutpatientPrescription[]>();
  readonly reconciliations = input.required<ReconciliationReview[]>();
  readonly dischargePlans = input.required<DischargePlan[]>();

  /** Each feature's own tone and label functions, so this panel cannot disagree with its own page. */
  protected readonly reconciliationTone = actionTone;
  protected readonly dischargeTone = statusTone;
  protected readonly dischargeProgress = progressLabel;
}
