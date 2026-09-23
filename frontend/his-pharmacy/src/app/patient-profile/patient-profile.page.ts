import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, SkeletonComponent, TimelineComponent, TimelineEntry, TimelineTone } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { MessageModule } from 'primeng/message';
import { TagModule } from 'primeng/tag';
import { PatientParameter } from '../queue/queue.models';
import { ageInDays, freshnessTone } from '../queue/patient-parameters';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { OutpatientPrescription } from '../outpatient/outpatient.models';
import { OutpatientPrescriptionService } from '../outpatient/outpatient.service';
import { DischargePlan, progressLabel, statusTone } from '../discharge/discharge.models';
import { DischargeService } from '../discharge/discharge.service';
import { ReconciliationReview, actionTone } from '../reconciliation/reconciliation.models';
import { ReconciliationService } from '../reconciliation/reconciliation.service';
import {
  MedicationChange,
  MedicationChangesSinceAdmission,
  MedicationProfileCompleteness,
  PROFILE_EVENT_KINDS,
  PatientMedicationProfile,
  ProfileEvent,
  ProfileEventKind,
  Provenance,
} from './patient-profile.models';
import { PatientProfileService } from './patient-profile.service';

/** How each kind of event is drawn on the timeline: an icon and a tone that say what happened before the text does. */
export const PROFILE_KIND_PRESENTATION: Record<ProfileEventKind, { icon: string; tone: TimelineTone }> = {
  order: { icon: 'pi-file', tone: 'primary' },
  verification: { icon: 'pi-check-circle', tone: 'success' },
  clarification: { icon: 'pi-question-circle', tone: 'warning' },
  dispense: { icon: 'pi-box', tone: 'success' },
  delivery: { icon: 'pi-send', tone: 'success' },
  reversal: { icon: 'pi-undo', tone: 'danger' },
  return: { icon: 'pi-replay', tone: 'warning' },
  intervention: { icon: 'pi-comments', tone: 'warning' },
};

/** Server routes are absolute (`/pharmacy/...`); the app's router is rooted at `/pharmacy/`. */
export function toAppRoute(route: string): string {
  return route.startsWith('/pharmacy/') ? route.slice('/pharmacy'.length) : route;
}

/** A `yyyy-MM-dd` for the API, or null when the picker is empty. */
export function toIsoDate(value: Date | null): string | null {
  if (!value) {
    return null;
  }
  const y = value.getFullYear();
  const m = String(value.getMonth() + 1).padStart(2, '0');
  const d = String(value.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

/**
 * The patient medication profile (HIS-065): one page per patient. The flags a pharmacist must not
 * miss are pinned at the top -- allergies, active CDS alerts, high-alert, controlled and restricted
 * medications among the open orders, and whether decision support was even available -- then the
 * HIS-055 parameters card, the orders still in the pipeline with "open in queue", and a timeline of
 * everything pharmacy did for the patient, filtered by kind and date.
 */
@Component({
  selector: 'his-pharmacy-patient-profile-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    DatePipe,
    FormsModule,
    RouterLink,
    AppShellLayoutComponent,
    PharmacyNavComponent,
    SkeletonComponent,
    TimelineComponent,
    ButtonModule,
    DatePickerModule,
    MessageModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="profile">
        @if (loading() && !profile()) {
          <gl-skeleton height="6rem" />
          <gl-skeleton height="12rem" />
        } @else if (loadError()) {
          <div class="pharmacy-empty">
            <span class="pharmacy-empty__icon"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i></span>
            <p class="pharmacy-empty__title">{{ 'profile.loadError' | translate }}</p>
            <p-button severity="secondary" [outlined]="true" [label]="'common.retry' | translate" (onClick)="load()" />
          </div>
        } @else if (profile(); as p) {
          <header class="profile__header">
            <div>
              <p class="profile__breadcrumb">
                <a routerLink="/patient-medications">{{ 'nav.patientMedications' | translate }}</a>
                <span aria-hidden="true"> / </span>
                <span>{{ p.patientMrn }}</span>
              </p>
              <h1>{{ p.patientName }}</h1>
              <p class="profile__subtitle">
                {{ p.patientMrn }} · {{ 'profile.dob' | translate }} {{ p.dateOfBirth | date: 'mediumDate' }}
                @if (p.parameters.ageYears !== null) {
                  · {{ 'parameters.age' | translate: { years: p.parameters.ageYears } }}
                }
              </p>
            </div>
            <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" [loading]="loading()" (onClick)="load()" />
          </header>

          <!-- Pinned: what must be read before anything is touched. Absent flags say so rather than vanish. -->
          <section class="profile__flags" aria-labelledby="profile-flags-title">
            <h2 class="profile__section-title" id="profile-flags-title">{{ 'profile.flags.title' | translate }}</h2>
            @if (p.flags.decisionSupportUnavailable) {
              <p-message severity="warn" [closable]="false">{{ 'profile.flags.cdsUnavailable' | translate }}</p-message>
            }
            <div class="profile__flag-grid">
              <div class="profile__flag" [class.profile__flag--hot]="p.flags.activeAllergies.length">
                <span class="profile__flag-label"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i> {{ 'profile.flags.allergies' | translate }}</span>
                @if (p.flags.activeAllergies.length) {
                  <ul class="profile__flag-list">
                    @for (a of p.flags.activeAllergies; track a) {
                      <li>{{ a }}</li>
                    }
                  </ul>
                } @else {
                  <span class="profile__muted">{{ 'profile.flags.none' | translate }}</span>
                }
              </div>
              <div class="profile__flag" [class.profile__flag--hot]="p.flags.activeAlerts.length">
                <span class="profile__flag-label"><i class="pi pi-bolt" aria-hidden="true"></i> {{ 'profile.flags.alerts' | translate }}</span>
                @if (p.flags.activeAlerts.length) {
                  <ul class="profile__flag-list">
                    @for (a of p.flags.activeAlerts; track a.id) {
                      <li>
                        <p-tag [severity]="alertSeverity(a.severity)" [value]="a.severity" />
                        {{ a.message }}
                        @if (a.recommendation) {
                          <span class="profile__muted">— {{ a.recommendation }}</span>
                        }
                      </li>
                    }
                  </ul>
                } @else {
                  <span class="profile__muted">{{ 'profile.flags.none' | translate }}</span>
                }
              </div>
              <div class="profile__flag" [class.profile__flag--hot]="p.flags.highAlertMedications.length || p.flags.controlledMedications.length || p.flags.restrictedAntimicrobials.length">
                <span class="profile__flag-label"><i class="pi pi-shield" aria-hidden="true"></i> {{ 'profile.flags.medications' | translate }}</span>
                <div class="profile__flag-tags">
                  @for (m of p.flags.highAlertMedications; track m) {
                    <p-tag severity="warn" [value]="('medications.flags.highAlert' | translate) + ': ' + m" />
                  }
                  @for (m of p.flags.controlledMedications; track m) {
                    <p-tag severity="danger" [value]="('medications.flags.controlled' | translate) + ': ' + m" />
                  }
                  @for (m of p.flags.restrictedAntimicrobials; track m) {
                    <p-tag severity="info" [value]="('profile.flags.restricted' | translate) + ': ' + m" />
                  }
                  @if (!p.flags.highAlertMedications.length && !p.flags.controlledMedications.length && !p.flags.restrictedAntimicrobials.length) {
                    <span class="profile__muted">{{ 'profile.flags.none' | translate }}</span>
                  }
                </div>
              </div>
            </div>
          </section>

          <div class="profile__two-up">
            <!-- The HIS-055 parameters card, the review page's own reading. -->
            <section class="profile__panel" aria-labelledby="profile-parameters-title">
              <h2 class="profile__section-title" id="profile-parameters-title">{{ 'parameters.title' | translate }}</h2>
              @let params = p.parameters;
              <p class="profile__muted">
                @if (params.biologicalSex) {
                  {{ params.biologicalSex }}
                }
                @if (params.isPaediatric) {
                  · <strong>{{ 'parameters.paediatric' | translate }}</strong>
                }
                @if (params.bodySurfaceAreaM2 !== null) {
                  · {{ 'parameters.bsa' | translate }} {{ params.bodySurfaceAreaM2 }} m²
                }
                @if (params.estimatedCreatinineClearanceMlMin !== null) {
                  · {{ 'parameters.crcl' | translate }} {{ params.estimatedCreatinineClearanceMlMin }} mL/min
                }
              </p>
              <div class="profile__parameter-grid">
                @for (parameter of params.parameters; track parameter.kind) {
                  <div class="profile__parameter" [class.profile__parameter--required]="parameter.required">
                    <span class="profile__muted">{{ 'parameters.kind.' + parameter.kind | translate }}</span>
                    <strong>
                      @if (parameter.value !== null) {
                        {{ parameter.value }} {{ parameter.unit }}
                      } @else {
                        {{ 'parameters.notOnChart' | translate }}
                      }
                    </strong>
                    <p-tag [severity]="freshnessTone(parameter)" [value]="parameterAgeLabel(parameter)" />
                  </div>
                }
              </div>
              @if (params.verificationBlocked) {
                <p-message severity="error" [closable]="false">
                  <strong>{{ 'parameters.blocked' | translate }}</strong>
                  <ul class="profile__flag-list">
                    @for (reason of params.blockingReasons; track reason) {
                      <li>{{ reason }}</li>
                    }
                  </ul>
                </p-message>
              }
            </section>

            <!-- Still in the pipeline: each opens the review, which is where the work is. -->
            <section class="profile__panel" aria-labelledby="profile-pending-title">
              <h2 class="profile__section-title" id="profile-pending-title">{{ 'profile.pending.title' | translate }} ({{ p.pendingOrders.length }})</h2>
              @if (p.pendingOrders.length) {
                <ul class="profile__pending">
                  @for (o of p.pendingOrders; track o.id) {
                    <li class="profile__pending-row">
                      <p-tag [severity]="prioritySeverity(o.priority)" [value]="'queue.priorities.' + o.priority | translate" />
                      <span class="profile__pending-med">{{ o.medicationDisplay }}</span>
                      <p-tag severity="secondary" [value]="'queue.statuses.' + o.status | translate" />
                      @if (o.openClarificationCount > 0) {
                        <p-tag severity="info" [value]="('queue.clarifications' | translate) + ' ' + o.openClarificationCount" />
                      }
                      @if (o.isVerifiedForCurrentVersion) {
                        <p-tag severity="success" [value]="'queue.verified' | translate" />
                      }
                      <p-button size="small" [text]="true" icon="pi pi-external-link" [label]="'profile.pending.openInQueue' | translate" [routerLink]="['/queue', o.id]" />
                    </li>
                  }
                </ul>
              } @else {
                <p class="profile__muted">{{ 'profile.pending.empty' | translate }}</p>
              }
            </section>
            <!-- Outpatient supply (spec §13; HIS-083): how many collections are left and when the
                 next one is due. A patient asking "when can I collect again" is answered here. -->
            @if (prescriptions().length) {
              <section class="profile__panel" aria-labelledby="profile-refills-title">
                <h2 class="profile__section-title" id="profile-refills-title">
                  {{ 'profile.refills.title' | translate }} ({{ prescriptions().length }})
                </h2>
                <ul class="profile__pending">
                  @for (prescription of prescriptions(); track prescription.id) {
                    <li class="profile__pending-row">
                      <span class="profile__pending-med">{{ prescription.medicationDisplay }}</span>
                      <p-tag
                        [severity]="prescription.fillsRemaining > 0 ? 'info' : 'secondary'"
                        [value]="prescription.fillsUsed + ' / ' + prescription.fillsAllowed"
                      />
                      <p-tag severity="secondary" [value]="'outpatient.statuses.' + prescription.status | translate" />
                      @if (prescription.isExternal) {
                        <p-tag severity="warn" [value]="'outpatient.external' | translate" />
                      }
                      <span class="profile__muted">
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
            <!-- Reconciliation (spec §29; HIS-095): what was decided about each medicine at each
                 care transition, and which questions are still with the prescriber. -->
            @if (reconciliations().length) {
              <section class="profile__panel" aria-labelledby="profile-recon-title">
                <h2 class="profile__section-title" id="profile-recon-title">
                  {{ 'profile.reconciliationTitle' | translate }} ({{ reconciliations().length }})
                </h2>
                <ul class="profile__pending">
                  @for (review of reconciliations(); track review.id) {
                    <li class="profile__pending-row">
                      <span class="profile__pending-med">
                        {{ 'medRec.transitions.' + review.transitionType | translate }}
                      </span>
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
                        <span class="profile__muted">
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

            <!-- Take-home supply (spec §30; HIS-095): what the patient left with, and whether
                 pharmacy had finished when they did. -->
            @if (dischargePlans().length) {
              <section class="profile__panel" aria-labelledby="profile-discharge-title">
                <h2 class="profile__section-title" id="profile-discharge-title">
                  {{ 'profile.dischargeTitle' | translate }} ({{ dischargePlans().length }})
                </h2>
                <ul class="profile__pending">
                  @for (plan of dischargePlans(); track plan.id) {
                    <li class="profile__pending-row">
                      <p-tag [severity]="dischargeTone(plan.status)" [value]="'discharge.statuses.' + plan.status | translate" />
                      <p-tag severity="secondary" [value]="dischargeProgress(plan)" />
                      <span class="profile__muted">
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
          </div>

          <!-- §18 "what changed since admission" (HIS-127). Discrepancies first, because a decision
               that disagrees with the chart is the row a pharmacist has to resolve before anything else. -->
          @if (changes(); as delta) {
            <section class="profile__panel" aria-labelledby="profile-changes-title">
              <h2 class="profile__section-title" id="profile-changes-title">
                {{ 'profile.changes.title' | translate }} <span class="profile__muted">({{ delta.changes.length }})</span>
              </h2>
              <p class="profile__muted">
                {{ 'profile.changes.admitted' | translate }} {{ delta.admittedAt | date: 'short' }}
              </p>

              @if (delta.discrepancyCount > 0) {
                <p-message severity="error" [closable]="false">
                  {{ 'profile.changes.discrepancies' | translate: { count: delta.discrepancyCount } }}
                </p-message>
              }
              @if (delta.unreconciledCount > 0) {
                <p-message severity="warn" [closable]="false">
                  {{ 'profile.changes.unreconciled' | translate: { count: delta.unreconciledCount } }}
                </p-message>
              }

              @if (delta.changes.length) {
                <ul class="profile__pending">
                  @for (change of delta.changes; track change.medicationName) {
                    <li class="profile__pending-row" [class.profile__row--flagged]="change.discrepancy">
                      <p-tag [severity]="changeTone(change)" [value]="'profile.changes.kinds.' + change.kind | translate" />
                      <span class="profile__pending-med">{{ change.medicationName }}</span>

                      <span class="profile__muted">
                        @if (change.atHome) {
                          {{ 'profile.changes.atHome' | translate }}: {{ regimen(change.atHome) }}
                        }
                        @if (change.atHome && change.now) {
                          <span aria-hidden="true"> → </span>
                        }
                        @if (change.now) {
                          {{ 'profile.changes.now' | translate }}: {{ regimen(change.now) }}
                        }
                      </span>

                      @if (change.decision) {
                        <p-tag severity="secondary" [value]="('profile.changes.decisions.' + change.decision | translate) + decidedSuffix(change)" />
                      }
                      @if (change.decisionWasAmended) {
                        <p-tag severity="info" [value]="'profile.changes.amended' | translate" />
                      }
                      @if (change.discrepancy) {
                        <span class="profile__discrepancy">{{ change.discrepancy }}</span>
                      }
                    </li>
                  }
                </ul>
              } @else {
                <p class="profile__muted">{{ 'profile.changes.empty' | translate }}</p>
              }
            </section>
          }

          <!-- §18 completeness (HIS-127): every figure says where it came from and how old it is, and
               what nobody recorded is named rather than left as an empty section. -->
          @if (completeness(); as c) {
            <section class="profile__panel" aria-labelledby="profile-completeness-title">
              <h2 class="profile__section-title" id="profile-completeness-title">
                {{ 'profile.completeness.title' | translate }}
              </h2>

              @if (c.gaps.length) {
                <ul class="profile__flag-list">
                  @for (gap of c.gaps; track gap.section + gap.message) {
                    <li class="profile__discrepancy">
                      <strong>{{ 'profile.completeness.sections.' + gap.section | translate }}</strong> — {{ gap.message }}
                    </li>
                  }
                </ul>
              }

              <h3 class="profile__subheading">
                {{ 'profile.completeness.homeMedications' | translate }} ({{ c.homeMedications.length }})
              </h3>
              @if (c.homeMedications.length) {
                <ul class="profile__pending">
                  @for (m of c.homeMedications; track m.medicationOrderId) {
                    <li class="profile__pending-row">
                      <span class="profile__pending-med">{{ m.medicationName }}</span>
                      <span class="profile__muted">{{ regimen(m) }}</span>
                      <span class="profile__muted">{{ provenanceLabel(m.provenance) }}</span>
                    </li>
                  }
                </ul>
              } @else {
                <p class="profile__muted">{{ 'profile.completeness.noHomeMedications' | translate }}</p>
              }

              <h3 class="profile__subheading">
                {{ 'profile.completeness.allergies' | translate }} ({{ c.allergies.length }})
              </h3>
              <ul class="profile__pending">
                @for (a of c.allergies; track a.id) {
                  <li class="profile__pending-row">
                    <span class="profile__pending-med">{{ a.allergen }}</span>
                    <p-tag [severity]="alertSeverity(a.severity)" [value]="a.severity" />
                    @if (a.provenance.isUnverified) {
                      <p-tag severity="warn" [value]="'profile.completeness.unconfirmed' | translate" />
                    }
                    <span class="profile__muted">{{ a.reactionDescription }} · {{ provenanceLabel(a.provenance) }}</span>
                  </li>
                }
              </ul>

              <h3 class="profile__subheading">{{ 'profile.completeness.labs' | translate }} ({{ c.labs.length }})</h3>
              <ul class="profile__pending">
                @for (lab of c.labs; track lab.id) {
                  <li class="profile__pending-row">
                    <span class="profile__pending-med">{{ lab.testName }}</span>
                    <span class="profile__muted">{{ lab.numericResult ?? lab.textResult }} {{ lab.unit }}</span>
                    @if (lab.criticalFlag) {
                      <p-tag severity="danger" [value]="'profile.completeness.critical' | translate" />
                    } @else if (lab.abnormalFlag) {
                      <p-tag severity="warn" [value]="'profile.completeness.abnormal' | translate" />
                    }
                    @if (lab.supersedesAnEarlierResult) {
                      <p-tag severity="info" [value]="'profile.completeness.corrected' | translate" />
                    }
                    <span class="profile__muted">{{ provenanceLabel(lab.provenance) }}</span>
                  </li>
                }
              </ul>

              <h3 class="profile__subheading">
                {{ 'profile.completeness.administrations' | translate }}
                <span class="profile__muted">{{ doseCountLabel(c) }}</span>
              </h3>
              <ul class="profile__pending">
                @for (a of c.administrations; track a.id) {
                  <li class="profile__pending-row">
                    <span class="profile__pending-med">{{ a.medicationName }}</span>
                    <span class="profile__muted">{{ a.scheduledAt | date: 'short' }} · {{ a.dose }} {{ a.route }}</span>
                    <p-tag [severity]="a.status === 'Given' ? 'success' : 'warn'" [value]="a.status" />
                    @if (a.notGivenReason) {
                      <span class="profile__muted">{{ a.notGivenReason }}</span>
                    }
                    @if (a.wasCorrected) {
                      <!-- The eMAR never rewrites an outcome, so the earlier row is shown, not dropped. -->
                      <p-tag severity="info" [value]="'profile.completeness.corrected' | translate" />
                      @for (h of a.correctionHistory; track h.id) {
                        <span class="profile__muted">
                          {{ 'profile.completeness.previously' | translate }}: {{ h.status }}
                          @if (h.notGivenReason) {
                            ({{ h.notGivenReason }})
                          }
                          · {{ h.recordedAt | date: 'short' }}
                        </span>
                      }
                    }
                    <span class="profile__muted">{{ provenanceLabel(a.provenance) }}</span>
                  </li>
                }
              </ul>
            </section>
          }

          <section class="profile__panel" aria-labelledby="profile-timeline-title">
            <div class="profile__timeline-head">
              <h2 class="profile__section-title" id="profile-timeline-title">
                {{ 'profile.timeline.title' | translate }} <span class="profile__muted">({{ p.timeline.totalCount }})</span>
              </h2>
              <div class="profile__filters" role="group" [attr.aria-label]="'profile.timeline.filters' | translate">
                @for (kind of kinds; track kind) {
                  <button
                    type="button"
                    class="profile__chip"
                    [class.profile__chip--on]="isKindOn(kind)"
                    [attr.aria-pressed]="isKindOn(kind)"
                    (click)="toggleKind(kind)"
                  >
                    <i class="pi {{ presentation[kind].icon }}" aria-hidden="true"></i>
                    {{ 'profile.kinds.' + kind | translate }}
                  </button>
                }
                <p-datepicker [ngModel]="fromDate()" (ngModelChange)="setDates($event, toDate())" dateFormat="yy-mm-dd" [showIcon]="true" [placeholder]="'profile.timeline.from' | translate" [showClear]="true" appendTo="body" inputId="profile-from" />
                <p-datepicker [ngModel]="toDate()" (ngModelChange)="setDates(fromDate(), $event)" dateFormat="yy-mm-dd" [showIcon]="true" [placeholder]="'profile.timeline.to' | translate" [showClear]="true" appendTo="body" inputId="profile-to" />
                @if (selectedKinds().size || fromDate() || toDate()) {
                  <p-button size="small" [text]="true" icon="pi pi-times" [label]="'common.clearFilters' | translate" (onClick)="clearFilters()" />
                }
              </div>
            </div>

            <gl-timeline [entries]="entries()" [ariaLabel]="'profile.timeline.title' | translate" [emptyText]="'profile.timeline.empty' | translate" />

            @if (p.timeline.totalCount > p.timeline.pageNumber * p.timeline.pageSize) {
              <p-button severity="secondary" [outlined]="true" [label]="'profile.timeline.loadMore' | translate" [loading]="loading()" (onClick)="loadMore()" />
            }
          </section>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './patient-profile.page.scss',
})
export class PatientProfilePage {
  private readonly route = inject(ActivatedRoute);
  private readonly service = inject(PatientProfileService);
  private readonly outpatientService = inject(OutpatientPrescriptionService);
  private readonly reconciliationService = inject(ReconciliationService);
  private readonly dischargeService = inject(DischargeService);
  private readonly translate = inject(TranslateService);

  protected readonly kinds = PROFILE_EVENT_KINDS;
  protected readonly presentation = PROFILE_KIND_PRESENTATION;
  protected readonly freshnessTone = freshnessTone;

  protected readonly profile = signal<PatientMedicationProfile | null>(null);

  /** The patient's outpatient prescriptions, for the refill panel (spec §13; HIS-083). */
  protected readonly prescriptions = signal<OutpatientPrescription[]>([]);
  protected readonly reconciliations = signal<ReconciliationReview[]>([]);

  /** §18 completeness and the admission delta (HIS-127), both read beside the profile. */
  protected readonly completeness = signal<MedicationProfileCompleteness | null>(null);
  protected readonly changes = signal<MedicationChangesSinceAdmission | null>(null);
  protected readonly dischargePlans = signal<DischargePlan[]>([]);

  protected readonly reconciliationTone = actionTone;
  protected readonly dischargeTone = statusTone;
  protected readonly dischargeProgress = progressLabel;
  protected readonly loading = signal(true);
  protected readonly loadError = signal(false);
  protected readonly selectedKinds = signal<ReadonlySet<ProfileEventKind>>(new Set());
  protected readonly fromDate = signal<Date | null>(null);
  protected readonly toDate = signal<Date | null>(null);
  /** Pages already fetched, appended by "load more". */
  protected readonly events = signal<ProfileEvent[]>([]);

  private readonly patientId = signal('');
  private pageNumber = 1;

  protected readonly entries = computed<TimelineEntry[]>(() =>
    this.events().map((e) => {
      const kind = e.kind as ProfileEventKind;
      const look = PROFILE_KIND_PRESENTATION[kind] ?? { icon: 'pi-circle-fill', tone: 'neutral' as TimelineTone };
      return {
        id: e.id,
        kind: e.kind,
        kindLabel: this.translate.instant(`profile.kinds.${e.kind}`),
        icon: look.icon,
        tone: look.tone,
        title: e.title,
        detail: e.detail,
        status: e.status ? this.statusLabel(e.kind, e.status) : null,
        at: e.occurredAt,
        route: toAppRoute(e.route),
      };
    }),
  );

  constructor() {
    this.route.paramMap.subscribe((params) => {
      this.patientId.set(params.get('id') ?? '');
      this.load();
    });
  }

  protected isKindOn(kind: ProfileEventKind): boolean {
    return this.selectedKinds().has(kind);
  }

  protected toggleKind(kind: ProfileEventKind): void {
    const next = new Set(this.selectedKinds());
    if (next.has(kind)) {
      next.delete(kind);
    } else {
      next.add(kind);
    }
    this.selectedKinds.set(next);
    this.load();
  }

  protected setDates(from: Date | null, to: Date | null): void {
    this.fromDate.set(from);
    this.toDate.set(to);
    this.load();
  }

  protected clearFilters(): void {
    this.selectedKinds.set(new Set());
    this.fromDate.set(null);
    this.toDate.set(null);
    this.load();
  }

  protected loadMore(): void {
    this.pageNumber += 1;
    this.fetch(true);
  }

  protected load(): void {
    this.pageNumber = 1;
    this.fetch(false);
    this.loadPrescriptions();
    this.loadReconciliation();
    this.loadCompleteness();
  }

  /**
   * Read separately from the profile, like the refills: §18's sections are additive, and a patient
   * with no admission at all still has a chart worth showing.
   */
  private loadCompleteness(): void {
    const patientId = this.patientId();

    if (!patientId) {
      return;
    }

    this.service.completeness(patientId).subscribe({
      next: (rows) => this.completeness.set(rows),
      error: () => this.completeness.set(null),
    });

    this.service.changesSinceAdmission(patientId).subscribe({
      next: (rows) => this.changes.set(rows),
      error: () => this.changes.set(null),
    });
  }

  /** Dose, route and frequency as written. Never parsed -- they are free text and comparing them is the job. */
  protected regimen(medication: { dose: string; route: string; frequency: string }): string {
    return [medication.dose, medication.route, medication.frequency].filter(Boolean).join(' · ');
  }

  /** "Allergy record · Pat Pharm · 2 days old", or "· not confirmed" where nobody signed it off. */
  protected provenanceLabel(provenance: Provenance): string {
    const parts = [provenance.source];

    if (provenance.recordedBy) {
      parts.push(provenance.recordedBy);
    }

    if (provenance.ageDays !== null) {
      parts.push(this.translate.instant('profile.completeness.ageDays', { days: provenance.ageDays }));
    } else {
      parts.push(this.translate.instant('profile.completeness.noTimestamp'));
    }

    if (provenance.isUnverified) {
      parts.push(this.translate.instant('profile.completeness.unverified'));
    }

    return parts.join(' · ');
  }

  /** Doses beside rows, so the difference a correction makes is visible rather than hidden. */
  protected doseCountLabel(completeness: MedicationProfileCompleteness): string {
    return this.translate.instant('profile.completeness.doseCount', {
      doses: completeness.dosesGiven,
      rows: completeness.administrationRowsRead,
    });
  }

  protected decidedSuffix(change: MedicationChange): string {
    return change.decidedBy ? ` · ${change.decidedBy}` : '';
  }

  protected changeTone(change: MedicationChange): 'danger' | 'warn' | 'success' | 'info' | 'secondary' {
    if (change.discrepancy) {
      return 'danger';
    }

    switch (change.kind) {
      case 'Continued':
        return 'success';
      case 'Changed':
        return 'warn';
      case 'NotReconciled':
        return 'warn';
      case 'StartedInHospital':
        return 'info';
      default:
        return 'secondary';
    }
  }

  /**
   * Read separately from the profile: the refill panel is additive, and a pharmacy with no
   * outpatient prescriptions should not see the whole profile fail because of an empty list.
   */
  private loadPrescriptions(): void {
    const patientId = this.patientId();

    if (!patientId) {
      return;
    }

    this.outpatientService.prescriptions({ patientId }).subscribe({
      next: (rows) => this.prescriptions.set(rows),
      error: () => this.prescriptions.set([]),
    });
  }

  /**
   * Read separately from the profile, like the refills: a pharmacy whose reconciliation module is
   * not permissioned for this user should still see the rest of the chart.
   */
  private loadReconciliation(): void {
    const patientId = this.patientId();

    if (!patientId) {
      return;
    }

    this.reconciliationService.forPatient(patientId).subscribe({
      next: (rows) => this.reconciliations.set(rows),
      error: () => this.reconciliations.set([]),
    });

    this.dischargeService.forPatient(patientId).subscribe({
      next: (rows) => this.dischargePlans.set(rows),
      error: () => this.dischargePlans.set([]),
    });
  }

  protected parameterAgeLabel(parameter: PatientParameter): string {
    if (parameter.freshness === 'Missing') {
      return this.translate.instant('parameters.missing');
    }
    const days = ageInDays(parameter.measuredAt) ?? 0;
    return this.translate.instant(parameter.freshness === 'Fresh' ? 'parameters.ageFresh' : 'parameters.ageStale', { days });
  }

  protected alertSeverity(severity: string): 'danger' | 'warn' | 'info' {
    switch (severity) {
      case 'Critical':
      case 'High':
        return 'danger';
      case 'Moderate':
      case 'Medium':
        return 'warn';
      default:
        return 'info';
    }
  }

  protected prioritySeverity(priority: string): 'danger' | 'warn' | 'secondary' {
    switch (priority) {
      case 'Stat':
        return 'danger';
      case 'Urgent':
        return 'warn';
      default:
        return 'secondary';
    }
  }

  /** The queue's own status words where the status is an order status; the raw word otherwise. */
  private statusLabel(kind: string, status: string): string {
    if (kind === 'order') {
      const key = `queue.statuses.${status}`;
      const translated = this.translate.instant(key);
      return translated === key ? status : translated;
    }
    return status;
  }

  private fetch(append: boolean): void {
    const id = this.patientId();
    if (!id) {
      return;
    }
    this.loading.set(true);
    this.loadError.set(false);
    this.service
      .profile(id, {
        kinds: [...this.selectedKinds()],
        fromDate: toIsoDate(this.fromDate()),
        toDate: toIsoDate(this.toDate()),
        pageNumber: this.pageNumber,
      })
      .subscribe({
        next: (profile) => {
          this.profile.set(profile);
          this.events.set(append ? [...this.events(), ...profile.timeline.items] : profile.timeline.items);
          this.loading.set(false);
        },
        error: () => {
          this.loadError.set(true);
          this.loading.set(false);
        },
      });
  }
}
