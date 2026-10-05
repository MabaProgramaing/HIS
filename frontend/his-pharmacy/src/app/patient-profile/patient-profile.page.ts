import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, SkeletonComponent, TimelineComponent, TimelineEntry, TimelineTone } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { MessageModule } from 'primeng/message';
import { TagModule } from 'primeng/tag';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { ProfileFlagsComponent } from './profile-flags.component';
import { ProfileBreakGlassComponent } from './profile-break-glass.component';
import { ProfileLoadErrorComponent } from './profile-load-error.component';
import { ProfileParametersComponent } from './profile-parameters.component';
import { ProfilePendingComponent } from './profile-pending.component';
import { ProfileSupplyPanelsComponent } from './profile-supply-panels.component';
import { ProfileTimelineFiltersComponent } from './profile-timeline-filters.component';
import { alertSeverity } from './profile-tone';
import { OutpatientPrescription } from '../outpatient/outpatient.models';
import { OutpatientPrescriptionService } from '../outpatient/outpatient.service';
import { DischargePlan } from '../discharge/discharge.models';
import { DischargeService } from '../discharge/discharge.service';
import { ReconciliationReview } from '../reconciliation/reconciliation.models';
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
    RouterLink,
    AppShellLayoutComponent,
    PharmacyNavComponent,
    ProfileFlagsComponent,
    ProfileBreakGlassComponent,
    ProfileLoadErrorComponent,
    ProfileParametersComponent,
    ProfilePendingComponent,
    ProfileSupplyPanelsComponent,
    ProfileTimelineFiltersComponent,
    SkeletonComponent,
    TimelineComponent,
    ButtonModule,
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
        } @else if (breakGlassRequired()) {
          <his-pharmacy-profile-break-glass [patientId]="patientIdValue()" (opened)="load()" />
        } @else if (loadError()) {
          <his-pharmacy-profile-load-error (retried)="load()" />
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
          <his-pharmacy-profile-flags [flags]="p.flags" />

          <div class="profile__two-up">
            <!-- The HIS-055 parameters card, the review page's own reading. -->
            <his-pharmacy-profile-parameters [parameters]="p.parameters" />

            <!-- Still in the pipeline: each opens the review, which is where the work is. -->
            <his-pharmacy-profile-pending [orders]="p.pendingOrders" />
            <!-- Supply and decisions across transitions: outpatient refills, reconciliation reviews
                 and take-home supply. One component, because they are one question asked three times
                 and a reader always sees them together (HIS-172). -->
            <his-pharmacy-profile-supply-panels
              [prescriptions]="prescriptions()"
              [reconciliations]="reconciliations()"
              [dischargePlans]="dischargePlans()"
            />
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
              <his-pharmacy-profile-timeline-filters
                [selected]="selectedKinds()"
                [fromDate]="fromDate()"
                [toDate]="toDate()"
                [icons]="kindIcons"
                (kindToggled)="toggleKind($event)"
                (datesChanged)="setDates($event.from, $event.to)"
                (filtersCleared)="clearFilters()"
              />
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

  /** Just the icons, for the filter chips: the tone belongs to the entries this page builds. */
  protected readonly kindIcons = Object.fromEntries(
    PROFILE_EVENT_KINDS.map((kind) => [kind, PROFILE_KIND_PRESENTATION[kind].icon]),
  ) as Record<ProfileEventKind, string>;

  protected readonly profile = signal<PatientMedicationProfile | null>(null);

  /** The patient's outpatient prescriptions, for the refill panel (spec §13; HIS-083). */
  protected readonly prescriptions = signal<OutpatientPrescription[]>([]);
  protected readonly reconciliations = signal<ReconciliationReview[]>([]);

  /** §18 completeness and the admission delta (HIS-127), both read beside the profile. */
  protected readonly completeness = signal<MedicationProfileCompleteness | null>(null);
  protected readonly changes = signal<MedicationChangesSinceAdmission | null>(null);
  protected readonly dischargePlans = signal<DischargePlan[]>([]);

  protected readonly loading = signal(true);
  protected readonly loadError = signal(false);
  /** The server refused the profile until the pharmacist says why (spec §47). */
  protected readonly breakGlassRequired = signal(false);
  protected readonly selectedKinds = signal<ReadonlySet<ProfileEventKind>>(new Set());
  protected readonly fromDate = signal<Date | null>(null);
  protected readonly toDate = signal<Date | null>(null);
  /** Pages already fetched, appended by "load more". */
  protected readonly events = signal<ProfileEvent[]>([]);

  private readonly patientId = signal('');
  protected readonly patientIdValue = this.patientId.asReadonly();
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

  /**
   * Still used by the completeness panel's own alert list (HIS-172 moved the mapper, not this caller).
   * The flags panel imports the same function, so the two cannot drift.
   */
  protected readonly alertSeverity = alertSeverity;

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
    this.breakGlassRequired.set(false);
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
        error: (error: { title?: string }) => {
          if (error?.title === 'Pharmacy.BreakGlassRequired') {
            this.breakGlassRequired.set(true);
          } else {
            this.loadError.set(true);
          }
          this.loading.set(false);
        },
      });
  }
}
