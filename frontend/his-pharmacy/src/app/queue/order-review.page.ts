import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {
  AppShellLayoutComponent,
  DataTableCellDirective,
  DataTableComponent,
  PermissionService,
  ToastService,
  isAppError,
  type DataTableColumn,
  type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AutoCompleteCompleteEvent, AutoCompleteModule } from 'primeng/autocomplete';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputNumberModule } from 'primeng/inputnumber';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { MedicationAlternative } from '../formulary/formulary.models';
import { FormularyService } from '../formulary/formulary.service';
import { MedicationProduct } from '../products/product.models';
import { ProductService } from '../products/product.service';
import { PharmacyLocation } from '../locations/location.models';
import { LocationService } from '../locations/location.service';
import { PharmacyLookupComponent } from '../shared/pharmacy-lookup.component';
import { PharmacyLookupItem } from '../shared/pharmacy-reference.service';
import { ReviewDispenseHistoryComponent } from './review-dispense-history.component';
import { ReviewPatientContextComponent } from './review-patient-context.component';
import { ReviewReturnsHistoryComponent } from './review-returns-history.component';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { writeErrorMessage } from '../shared/write-conflict';
import { PharmacyAvailabilityComponent } from '../stock/availability.component';
import { EligibleLotAvailability } from '../stock/stock.models';
import {
  Dispense,
  DispensableLot,
  LotSuggestion,
  LotSuggestions,
  OrderFulfilmentReconciliation,
  PharmacyOrderVersion,
  PharmacyQueueItem,
  PharmacyReturn,
  PrescriberClarification,
  ReturnDisposition,
  ReturnableLine,
  ReturnIneligibilityReason,
  PharmacyStaffMember,
  DecisionSupportFinding,
  VerificationContext,
  VerificationIssueInput,
  VerificationIssueSeverity,
  VerificationIssueType,
  VerificationReservation,
  VerificationOutcome,
  PatientParameter,
  OrderPriority,
} from './queue.models';
import { AllergyClarification } from '../cds/cds.models';
import { DoseCalculation, outcomeTone } from '../dose-safety/dose-safety.models';
import { StewardshipService } from '../stewardship/stewardship.service';
import { DoseSafetyService } from '../dose-safety/dose-safety.service';
import { DoseReconciliationComponent } from '../doses/dose-reconciliation.component';
import { CdsService } from '../cds/cds.service';
import { PharmacyAuthorizationRequest } from '../authorizations/authorization.models';
import { PharmacyAuthorizationService } from '../authorizations/authorization.service';
import { QueueService } from './queue.service';
import { MedicationConceptLookup } from '../medications/medication.models';
import { MedicationService } from '../medications/medication.service';
import { RoutingOutcome } from '../routing/routing.models';
import { InterchangeApplication, InterchangeEvaluation, SubstitutionAcknowledgement } from '../substitution/substitution.models';
import { SubstitutionService } from '../substitution/substitution.service';
import { PharmacyRoutingService } from '../routing/routing.service';
import { ageInDays, freshnessTone } from './patient-parameters';
import { isReversalReasonValid } from './dispense-reversal';

const OUTCOMES: VerificationOutcome[] = [
  'Verified',
  'VerifiedWithIntervention',
  'ClarificationRequired',
  'NotVerified',
  'OnHold',
];

const ISSUE_TYPES: VerificationIssueType[] = [
  'Allergy',
  'DrugInteraction',
  'DuplicateTherapy',
  'DoseOutOfRange',
  'RouteMismatch',
  'FrequencyConcern',
  'RenalAdjustment',
  'HepaticAdjustment',
  'PediatricDosing',
  'PregnancyOrLactation',
  'FormularyRestriction',
  'NonFormulary',
  'ControlledSubstance',
  'HighAlertMedication',
  'LasaRisk',
  'AntimicrobialStewardship',
  'MonitoringRequired',
  'IncompatibilityOrStability',
  'ProductUnavailable',
  'Other',
];

const SEVERITIES: VerificationIssueSeverity[] = ['Informational', 'Monitor', 'Significant', 'Contraindicated'];

const DISPOSITIONS: ReturnDisposition[] = ['Restock', 'Waste', 'Quarantine'];

interface IssueRow {
  issueType: VerificationIssueType;
  severity: VerificationIssueSeverity;
  detail: string;
  override: boolean;
  overrideReason: PharmacyLookupItem | null;
  overrideNotes: string;
}

/**
 * Pharmacist review of one order, end to end (spec §16, §24): the safety context, the decision and
 * its structured findings, the prescriber conversation, and -- once cleared -- the dispense itself.
 *
 * The dispense panel only appears when the order is actually dispensable, so the screen never offers
 * an action the server would refuse.
 */
@Component({
  selector: 'his-pharmacy-order-review-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    DatePipe,
    AppShellLayoutComponent,
    FormsModule,
    ReactiveFormsModule,
    RouterLink,
    PharmacyNavComponent,
    ReviewDispenseHistoryComponent,
    ReviewPatientContextComponent,
    ReviewReturnsHistoryComponent,
    DoseReconciliationComponent,
    PharmacyAvailabilityComponent,
    PharmacyLookupComponent,
    AutoCompleteModule,
    ButtonModule,
    CheckboxModule,
    DataTableCellDirective,
    DataTableComponent,
    DialogModule,
    InputNumberModule,
    MessageModule,
    SelectModule,
    TagModule,
    TextareaModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="review">
        <header class="review__header">
          <div>
            <h1>{{ 'review.title' | translate }}</h1>
            <p class="review__subtitle">{{ order()?.medicationDisplay }}</p>
          </div>
          <p-button severity="secondary" [text]="true" [label]="'common.back' | translate" routerLink="/queue" />
        </header>

        @if (context(); as ctx) {
          <his-pharmacy-review-patient-context
            [context]="ctx"
            [allergyClarifications]="allergyClarifications()"
            [pharmacyLocationId]="order()?.pharmacyLocationId ?? null"
          />

          <!-- Restricted or off-formulary medicine: what has been asked, and of whom (spec §6; HIS-085). -->
          @if (authorizations().length > 0) {
            <section class="review__section">
              <h2>{{ 'authorizations.title' | translate }}</h2>
              @for (authorization of authorizations(); track authorization.id) {
                <p-message
                  [severity]="authorization.authorizes ? 'success' : authorization.status === 'Rejected' ? 'error' : 'warn'"
                  [closable]="false"
                >
                  {{ 'authorizations.kinds.' + authorization.kind | translate }} ·
                  {{ 'authorizations.statuses.' + authorization.status | translate }}
                  @if (authorization.clinicalRationaleName) {
                    · {{ authorization.clinicalRationaleName }}
                  }
                  @if (authorization.taskDeepLink) {
                    ·
                    <a [href]="authorization.taskDeepLink" target="_blank" rel="noopener">
                      {{ 'authorizations.openTask' | translate }}
                    </a>
                  }
                </p-message>
              }
            </section>
          }

          @if (versions().length > 1) {
            <section class="review__section">
              <h2>{{ 'review.versions.title' | translate }}</h2>
              <p class="review__meta">{{ 'review.versions.hint' | translate }}</p>

              <gl-data-table [items]="versions()" [columns]="versionColumns()" [lazy]="false" [rowKey]="'id'" [rowClass]="versionRowClass">
                <ng-template glCell="version" let-version>
                  v{{ version.orderVersion }}
                  @if (version.isCurrentVersion) {
                    <p-tag severity="info" [value]="'review.versions.current' | translate" />
                  }
                </ng-template>
                <ng-template glCell="status" let-version>
                  <p-tag severity="secondary" [value]="'queue.statuses.' + version.status | translate" />
                  @if (version.amendmentReason) {
                    <span class="review__meta">{{ version.amendmentReason }}</span>
                  }
                </ng-template>
              </gl-data-table>
            </section>
          }

          <section class="review__section review__parameters">
            <h2>{{ 'parameters.title' | translate }}</h2>
            @let params = ctx.patientParameters;
            <p class="review__meta">
              @if (params.ageYears !== null) {
                {{ 'parameters.age' | translate: { years: params.ageYears } }}
                @if (params.isPaediatric) {
                  · <strong>{{ 'parameters.paediatric' | translate }}</strong>
                }
              }
              @if (params.biologicalSex) {
                · {{ params.biologicalSex }}
              }
              @if (params.bodySurfaceAreaM2 !== null) {
                · {{ 'parameters.bsa' | translate }} {{ params.bodySurfaceAreaM2 }} m²
              }
              @if (params.estimatedCreatinineClearanceMlMin !== null) {
                · {{ 'parameters.crcl' | translate }} {{ params.estimatedCreatinineClearanceMlMin }} mL/min
                <span class="review__meta">
                  ({{ 'doseSafety.methods.' + (params.renalMethod ?? 'CockcroftGault') | translate }})
                </span>
              }
              @if (params.riskClass) {
                · {{ 'doseSafety.riskClasses.' + params.riskClass | translate }}
              }
            </p>
            <div class="review__parameter-grid">
              @for (parameter of params.parameters; track parameter.kind) {
                <div class="review__parameter" [class.review__parameter--required]="parameter.required">
                  <span class="review__label">{{ 'parameters.kind.' + parameter.kind | translate }}</span>
                  <strong>
                    @if (parameter.value !== null) {
                      {{ parameter.value }} {{ parameter.unit }}
                    } @else {
                      {{ 'parameters.notOnChart' | translate }}
                    }
                  </strong>
                  <p-tag [severity]="freshnessTone(parameter)" [value]="parameterAgeLabel(parameter)" />
                  @if (parameter.source) {
                    <span class="review__meta">{{ parameter.source }}</span>
                  }
                  @if (parameter.required) {
                    <span class="review__meta">{{ 'parameters.requiredWithin' | translate: { days: parameter.maxAgeDays } }}</span>
                  }
                </div>
              }
            </div>
            @if (params.hepaticFlags.length) {
              <ul class="review__list">
                @for (flag of params.hepaticFlags; track flag.testName) {
                  <li>
                    {{ flag.testName }}: {{ flag.value }} {{ flag.unit }}
                    @if (flag.isAbnormal) {
                      <p-tag severity="warn" [value]="'parameters.abnormal' | translate" />
                    }
                    <span class="review__meta">{{ flag.resultedAt | date: 'yyyy-MM-dd' }}</span>
                  </li>
                }
              </ul>
            }
            @if (params.verificationBlocked) {
              <p-message severity="error" [closable]="false">
                <strong>{{ 'parameters.blocked' | translate }}</strong>
                <ul class="review__list">
                  @for (reason of params.blockingReasons; track reason) {
                    <li>{{ reason }}</li>
                  }
                </ul>
                @if (params.staleOverrideAllowed === false) {
                  <!-- The class refuses (spec §20; HIS-088): no override is offered, because here the
                       missing number is the dose. -->
                  <div>{{ 'doseSafety.overrideRefused' | translate }}</div>
                } @else if (staleOverrideReason(); as reason) {
                  <div>{{ 'parameters.overrideArmed' | translate }}: {{ reason }}</div>
                } @else if (canOverrideStale()) {
                  <p-button [text]="true" [label]="'parameters.override' | translate" (onClick)="openStaleOverride()" />
                } @else {
                  <div>{{ 'parameters.noOverridePermission' | translate }}</div>
                }
              </p-message>
            }
          </section>

          <!-- Antimicrobial stewardship (spec §23; HIS-089): the context an antimicrobial order
               needs. Shown only for an antimicrobial, because a card that appears on every order is
               a card nobody reads on the one where it matters. -->
          @if (ctx.antimicrobialLevel !== 'NotAntimicrobial') {
            <section class="review__section">
              <h2>{{ 'stewardship.courseTitle' | translate }}</h2>

              <p class="review__meta">
                {{ 'stewardship.levels.' + ctx.antimicrobialLevel | translate }}
                @if (courseSaved()) {
                  · {{ 'stewardship.courseSaved' | translate }}
                }
              </p>

              <div class="review__dose-inputs">
                <his-pharmacy-lookup
                  catalog="antimicrobial-indication"
                  [label]="'stewardship.indication' | translate"
                  [selected]="indication()"
                  (selectedChange)="indication.set($event)"
                />

                <label for="planned-duration">{{ 'stewardship.plannedDuration' | translate }}</label>
                <p-inputnumber
                  inputId="planned-duration"
                  [(ngModel)]="plannedDurationDays"
                  [min]="1"
                  [max]="365"
                  [ngModelOptions]="{ standalone: true }"
                />

                <p-button
                  [label]="'stewardship.saveCourse' | translate"
                  icon="pi pi-save"
                  [disabled]="!canRecordCourse()"
                  (onClick)="saveCourse()"
                />
              </div>
            </section>
          }

          <!-- Dose safety (spec §20; HIS-088): the arithmetic done once, with the inputs beside the
               answer, and the pharmacist's own frequency and infusion figures that the order cannot
               state. -->
          <section class="review__section">
            <h2>{{ 'doseSafety.title' | translate }}</h2>

            <div class="review__dose-inputs">
              <label for="doses-per-day">{{ 'doseSafety.dosesPerDay' | translate }}</label>
              <p-inputnumber inputId="doses-per-day" [(ngModel)]="dosesPerDay" [min]="1" [max]="48" [ngModelOptions]="{ standalone: true }" />

              <label for="total-volume">{{ 'doseSafety.totalVolume' | translate }}</label>
              <p-inputnumber inputId="total-volume" [(ngModel)]="totalVolumeMl" [min]="1" [max]="10000" [ngModelOptions]="{ standalone: true }" />

              <label for="duration-minutes">{{ 'doseSafety.duration' | translate }}</label>
              <p-inputnumber inputId="duration-minutes" [(ngModel)]="durationMinutes" [min]="1" [max]="1440" [ngModelOptions]="{ standalone: true }" />

              <p-button
                [label]="'doseSafety.calculate' | translate"
                icon="pi pi-calculator"
                [loading]="calculating()"
                [disabled]="!canCalculate()"
                (onClick)="calculate()"
              />
            </div>

            @if (latestCalculation(); as calc) {
              <div class="review__parameter-grid">
                <div class="review__parameter">
                  <span class="review__label">{{ 'doseSafety.renalFunction' | translate }}</span>
                  <strong>
                    @if (calc.renalFunctionMlMin !== null) {
                      {{ calc.renalFunctionMlMin }} mL/min
                    } @else {
                      {{ 'doseSafety.notCalculated' | translate }}
                    }
                  </strong>
                  <span class="review__meta">
                    {{ 'doseSafety.methods.' + (calc.renalMethod ?? 'CockcroftGault') | translate }}
                    @if (calc.renalMethodVersion) {
                      ({{ calc.renalMethodVersion }})
                    }
                  </span>
                  @if (!calc.inputsFresh) {
                    <p-tag severity="warn" [value]="'doseSafety.inputsStale' | translate" />
                  }
                </div>

                <div class="review__parameter">
                  <span class="review__label">{{ 'doseSafety.doseCheck' | translate }}</span>
                  <strong>
                    @if (calc.dosePerKg !== null) {
                      {{ calc.dosePerKg }} /kg
                    } @else {
                      —
                    }
                  </strong>
                  <p-tag [severity]="outcomeTone(calc.paediatricOutcome)" [value]="'doseSafety.outcomes.' + calc.paediatricOutcome | translate" />
                  @if (calc.maxDosePerKg !== null) {
                    <span class="review__meta">{{ 'doseSafety.limitPerKg' | translate: { limit: calc.maxDosePerKg } }}</span>
                  }
                  @if (calc.dosePerKgPerDay !== null) {
                    <span class="review__meta">{{ 'doseSafety.perDay' | translate: { value: calc.dosePerKgPerDay } }}</span>
                  }
                  @if (calc.dosePerBsa !== null) {
                    <span class="review__meta">{{ 'doseSafety.perBsa' | translate: { value: calc.dosePerBsa } }}</span>
                  }
                </div>

                @if (calc.rateMlPerHour !== null) {
                  <div class="review__parameter">
                    <span class="review__label">{{ 'doseSafety.infusionRate' | translate }}</span>
                    <strong>{{ calc.rateMlPerHour }} mL/h</strong>
                    @if (calc.concentrationMgPerMl !== null) {
                      <span class="review__meta">{{ 'doseSafety.concentration' | translate: { value: calc.concentrationMgPerMl } }}</span>
                    }
                    <span class="review__meta">{{ 'doseSafety.over' | translate: { minutes: calc.durationMinutes } }}</span>
                  </div>
                }

                <div class="review__parameter">
                  <span class="review__label">{{ 'doseSafety.inputs' | translate }}</span>
                  <span class="review__meta">{{ 'doseSafety.inputSummary' | translate: inputSummary(calc) }}</span>
                  <span class="review__meta">{{ calc.calculatedAt | date: 'yyyy-MM-dd HH:mm' }} · {{ calc.calculatedByName }}</span>
                </div>
              </div>

              @if (calc.notes) {
                <p class="review__meta">{{ calc.notes }}</p>
              }

              @if (calc.paediatricOutcome === 'Exceeded' || calc.paediatricOutcome === 'CannotEvaluate') {
                <p-button
                  [text]="true"
                  icon="pi pi-flag"
                  [label]="'doseSafety.recordIntervention' | translate"
                  [disabled]="!canRecordIntervention() || interventionRecorded()"
                  (onClick)="recordDoseIntervention(calc)"
                />
              }
            } @else {
              <p class="review__meta">{{ 'doseSafety.noneYet' | translate }}</p>
            }
          </section>

          @if (!ctx.medicationConceptId) {
            <section class="review__section">
              <h2>{{ 'review.mapMedication' | translate }}</h2>
              <p-message severity="warn" [closable]="false">{{ 'review.unmappedNotice' | translate }}</p-message>
              @if (canManageOrder()) {
                <p class="review__meta">{{ 'review.mapHint' | translate: { ordered: order()?.medicationDisplay ?? '' } }}</p>
                <div class="review__handling">
                  <label class="review__handling-field" for="review-map-concept">
                    <span>{{ 'review.catalogMedication' | translate }}</span>
                    <p-autocomplete
                      inputId="review-map-concept"
                      [ngModel]="mapConcept()"
                      (ngModelChange)="mapConcept.set($event)"
                      [suggestions]="conceptSuggestions()"
                      (completeMethod)="searchConcepts($event)"
                      [forceSelection]="true"
                      [delay]="250"
                      [showClear]="true"
                      optionLabel="label"
                      appendTo="body"
                    />
                  </label>
                  <p-button
                    [label]="'review.mapToCatalog' | translate"
                    [loading]="handling()"
                    [disabled]="!mapConcept() || handling()"
                    (onClick)="mapMedication()"
                  />
                </div>
              } @else {
                <p class="review__meta">{{ 'review.unmappedHint' | translate }}</p>
              }
            </section>
          }

          @if (canManageOrder() && order(); as current) {
            <section class="review__section">
              <h2>{{ 'review.orderHandling' | translate }}</h2>
              <div class="review__handling">
                <label class="review__handling-field" for="review-priority">
                  <span>{{ 'review.priority' | translate }}</span>
                  <p-select
                    inputId="review-priority"
                    [options]="priorityOptions"
                    [ngModel]="current.priority"
                    (ngModelChange)="changePriority($event)"
                    [disabled]="handling()"
                    appendTo="body"
                  />
                </label>
                <label class="review__handling-field" for="review-location">
                  <span>{{ 'review.dispensingLocation' | translate }}</span>
                  <p-select
                    inputId="review-location"
                    [options]="locations()"
                    optionLabel="nameEn"
                    optionValue="id"
                    [ngModel]="current.pharmacyLocationId"
                    (ngModelChange)="changeLocation($event)"
                    [placeholder]="'review.unassigned' | translate"
                    [disabled]="handling()"
                    appendTo="body"
                  />
                </label>
                @if (!isClosed(current.status)) {
                  <p-button
                    icon="pi pi-directions"
                    severity="secondary"
                    [outlined]="true"
                    [label]="'review.rerouteByRules' | translate"
                    [loading]="handling()"
                    [disabled]="handling()"
                    (onClick)="reroute()"
                  />
                }
              </div>
              @if (rerouteOutcome(); as outcome) {
                <p-message [severity]="outcome.pharmacyLocationId ? 'success' : 'warn'" [closable]="false">
                  {{ outcome.reason }}
                </p-message>
              }
            </section>
          }

          <section class="review__section">
            <h2>{{ 'decisionSupport.title' | translate }}</h2>

            @if (ctx.decisionSupportUnavailable) {
              <!-- Degraded, never silently clean (spec §17; HIS-087): a source that did not answer
                   and a source that found nothing are the same empty list and different facts. -->
              <div class="review__degraded" role="alert">
                <i class="pi pi-exclamation-triangle" aria-hidden="true"></i>
                <div>
                  <strong>{{ 'decisionSupport.degradedTitle' | translate }}</strong>
                  <p>{{ 'decisionSupport.degradedBody' | translate }}</p>
                </div>
              </div>
            } @else if (!ctx.decisionSupportFindings.length) {
              <p class="review__meta">{{ 'decisionSupport.noFindings' | translate }}</p>
            } @else {
              <p class="review__hint">{{ 'decisionSupport.hint' | translate }}</p>
              <gl-data-table [items]="ctx.decisionSupportFindings" [columns]="findingColumns()" [lazy]="false" [rowKey]="'clinicalAlertId'" [rowActions]="findingRowActions()">
                <ng-template glCell="severity" let-finding>
                  <p-tag
                    [severity]="severityTone(finding.severity)"
                    [value]="'review.severities.' + finding.severity | translate"
                  />
                </ng-template>
                <ng-template glCell="message" let-finding>
                  {{ finding.message }}
                  @if (finding.recommendation) {
                    <div class="review__meta">{{ finding.recommendation }}</div>
                  }
                </ng-template>
              </gl-data-table>
            }
          </section>

          <section class="review__section">
            <h2>{{ 'review.verification' | translate }}</h2>

            @if (ctx.latestVerification; as latest) {
              <p-message [severity]="latest.appliesToCurrentOrderVersion ? 'info' : 'warn'" [closable]="false">
                {{ 'review.lastVerified' | translate }}: {{ 'review.outcomes.' + latest.outcome | translate }} —
                {{ latest.pharmacistName }} ({{ latest.verifiedAt }})
                @if (!latest.appliesToCurrentOrderVersion) {
                  · {{ 'review.staleVerification' | translate }}
                }
              </p-message>
            }

            @if (canVerify()) {
              <form [formGroup]="verifyForm" (ngSubmit)="verify()" class="review__form">
                <div class="review__grid">
                  <label class="review__field" for="verify-outcome">
                    {{ 'review.outcome' | translate }} <span aria-hidden="true">*</span>
                    <p-select
                      inputId="verify-outcome"
                      formControlName="outcome"
                      [options]="outcomeOptions()"
                      optionLabel="label"
                      optionValue="value"
                      appendTo="body"
                    />
                  </label>
                  <label class="review__check" for="verify-degraded">
                    <p-checkbox inputId="verify-degraded" formControlName="decisionSupportDegraded" [binary]="true" />
                    {{ 'review.decisionSupportDegraded' | translate }}
                  </label>
                </div>
                <p class="review__hint">{{ 'review.decisionSupportHint' | translate }}</p>

                <label class="review__field" for="verify-notes">
                  {{ 'review.notes' | translate }}
                  <textarea id="verify-notes" pTextarea rows="3" formControlName="notes"></textarea>
                </label>

                <h3>{{ 'review.findings' | translate }}</h3>
                <p class="review__hint">{{ 'review.findingsHint' | translate }}</p>

                @for (issue of issues(); track $index) {
                  <div class="review__issue">
                    <label class="review__field" [for]="'issue-type-' + $index">
                      {{ 'review.issueType' | translate }}
                      <p-select
                        [inputId]="'issue-type-' + $index"
                        [ngModel]="issue.issueType"
                        [ngModelOptions]="{ standalone: true }"
                        (ngModelChange)="updateIssue($index, { issueType: $event })"
                        [options]="issueTypeOptions()"
                        optionLabel="label"
                        optionValue="value"
                        appendTo="body"
                      />
                    </label>
                    <label class="review__field" [for]="'issue-severity-' + $index">
                      {{ 'review.severity' | translate }}
                      <p-select
                        [inputId]="'issue-severity-' + $index"
                        [ngModel]="issue.severity"
                        [ngModelOptions]="{ standalone: true }"
                        (ngModelChange)="updateIssue($index, { severity: $event })"
                        [options]="severityOptions()"
                        optionLabel="label"
                        optionValue="value"
                        appendTo="body"
                      />
                    </label>
                    <label class="review__field" [for]="'issue-detail-' + $index">
                      {{ 'review.detail' | translate }}
                      <textarea
                        [id]="'issue-detail-' + $index"
                        pTextarea
                        rows="2"
                        [ngModel]="issue.detail"
                        [ngModelOptions]="{ standalone: true }"
                        (ngModelChange)="updateIssue($index, { detail: $event })"
                      ></textarea>
                    </label>
                    <label class="review__check" [for]="'issue-override-' + $index">
                      <p-checkbox
                        [inputId]="'issue-override-' + $index"
                        [ngModel]="issue.override"
                        [ngModelOptions]="{ standalone: true }"
                        (ngModelChange)="updateIssue($index, { override: $event })"
                        [binary]="true"
                      />
                      {{ 'review.override' | translate }}
                    </label>
                    @if (issue.override && requiresOverrideReason(issue.severity)) {
                      <his-pharmacy-lookup
                        catalog="reason-alert-override"
                        [label]="'review.overrideReason' | translate"
                        [required]="true"
                        [selected]="issue.overrideReason"
                        (selectedChange)="updateIssue($index, { overrideReason: $event })"
                      />
                    }
                    <p-button
                      icon="pi pi-trash"
                      severity="danger"
                      [text]="true"
                      [ariaLabel]="'review.removeFinding' | translate: { number: $index + 1 }"
                      (onClick)="removeIssue($index)"
                    />
                  </div>
                }

                <p-button icon="pi pi-plus" [text]="true" [label]="'review.addFinding' | translate" (onClick)="addIssue()" />

                @if (verifyError(); as message) {
                  <p-message severity="error" [closable]="false">{{ message }}</p-message>
                }

                <!--
                  What the signature did to the stock (spec §8.1; HIS-109). Never an error: a hold
                  that could not be placed does not fail the verification, and saying so here is the
                  difference between a pharmacist knowing now and finding out at the shelf.
                -->
                @if (reservationOutcome(); as reservation) {
                  <p-message [severity]="reservation.held ? 'success' : 'info'" [closable]="false">
                    @if (reservation.held) {
                      {{ 'review.stockHeld' | translate: { quantity: reservation.heldStockQuantity } }}
                    } @else {
                      {{ 'review.stockNotHeld' | translate: { reason: reservation.reason } }}
                    }
                  </p-message>
                }

                <div class="review__actions">
                  <p-button
                    type="submit"
                    [loading]="verifying()"
                    [disabled]="verifyForm.invalid || !ctx.medicationConceptId"
                    [label]="'review.recordVerification' | translate"
                  />
                </div>
              </form>
            }
          </section>

          <section class="review__section">
            <h2>{{ 'review.clarifications' | translate }}</h2>

            @if (ctx.openClarifications.length) {
              <gl-data-table [items]="ctx.openClarifications" [columns]="clarificationColumns()" [lazy]="false" [rowKey]="'id'" [rowActions]="clarificationRowActions()" />
            } @else {
              <p class="review__meta">{{ 'review.noOpenClarifications' | translate }}</p>
            }

            @if (canVerify()) {
              <p-button icon="pi pi-question-circle" [text]="true" [label]="'review.raiseClarification' | translate" (onClick)="clarifyVisible.set(true)" />
            }
          </section>

          @if (canSeeStock() && selectedLocationId() && (selectedProductId() || order()?.medicationConceptId)) {
            <section class="review__section review__section--stock">
              <h2>{{ 'stock.availabilityTitle' | translate }}</h2>
              <p class="review__hint">{{ 'stock.availabilityHint' | translate }}</p>
              <his-pharmacy-availability
                [locationId]="selectedLocationId()!"
                [productId]="selectedProductId()"
                [conceptId]="selectedProductId() ? null : order()?.medicationConceptId ?? null"
                [selectable]="!!selectedProductId()"
                [refreshToken]="availabilityRefresh()"
                (lotSelected)="onAvailabilityLotSelected($event)"
              />
            </section>
          }

          @if (order()?.isVerifiedForCurrentVersion && canDispense()) {
            <section class="review__section">
              <h2>
                {{ 'review.dispense' | translate }}
                @if (order()?.stockReservationId) {
                  <p-tag severity="info" [value]="'review.reserved' | translate: { quantity: order()?.reservedStockQuantity }" />
                }
              </h2>

              <div class="review__grid">
                <label class="review__field" for="dispense-location">
                  {{ 'locations.title' | translate }} <span aria-hidden="true">*</span>
                  <p-select
                    inputId="dispense-location"
                    [ngModel]="selectedLocationId()"
                    [ngModelOptions]="{ standalone: true }"
                    (ngModelChange)="onLocationChange($event)"
                    [options]="locations()"
                    optionLabel="nameEn"
                    optionValue="id"
                    appendTo="body"
                  />
                </label>
                <label class="review__check" for="dispense-substitute">
                  <p-checkbox
                    inputId="dispense-substitute"
                    [binary]="true"
                    [ngModel]="substituting()"
                    [ngModelOptions]="{ standalone: true }"
                    (ngModelChange)="toggleSubstitution()"
                    [disabled]="alternatives().length === 0"
                  />
                  {{ 'review.substitute' | translate }}
                </label>

                @if (substituting()) {
                  <label class="review__field" for="dispense-alternative">
                    {{ 'review.alternativeMedication' | translate }} <span aria-hidden="true">*</span>
                    <p-select
                      inputId="dispense-alternative"
                      [ngModel]="selectedAlternativeConceptId()"
                      [ngModelOptions]="{ standalone: true }"
                      (ngModelChange)="onAlternativeChange($event)"
                      [options]="alternatives()"
                      optionLabel="alternativeGenericName"
                      optionValue="alternativeConceptId"
                      appendTo="body"
                    />
                  </label>
                  <his-pharmacy-lookup
                    catalog="reason-medication-substitution"
                    [label]="'review.substitutionReason' | translate"
                    [required]="true"
                    [selected]="substitutionReason()"
                    (selectedChange)="substitutionReason.set($event)"
                  />
                  @if (selectedAlternative(); as alternative) {
                    <!-- The prescriber's agreement is a row they answered (spec §40; HIS-097), not a name
                         typed here: the dispense gate looks for that row. -->
                    <div class="review__acknowledgement">
                      @switch (acknowledgementFor(alternative.alternativeConceptId)?.status) {
                        @case ('Acknowledged') {
                          <p-message severity="success" [closable]="false">{{ 'review.ackAgreed' | translate }}</p-message>
                        }
                        @case ('Pending') {
                          <p-message severity="warn" [closable]="false">{{ 'review.ackWaiting' | translate }}</p-message>
                        }
                        @case ('Declined') {
                          <p-message severity="error" [closable]="false">
                            {{ 'review.ackDeclined' | translate }}
                            @if (acknowledgementFor(alternative.alternativeConceptId)?.decisionNote; as note) {
                              — {{ note }}
                            }
                          </p-message>
                        }
                        @default {
                          <p class="review__hint">
                            {{ (alternative.requiresPrescriberApproval ? 'review.ackRequired' : 'review.ackMayBeRequired') | translate }}
                          </p>
                          @if (canRequestAcknowledgement()) {
                            <p-button
                              icon="pi pi-send"
                              severity="secondary"
                              [outlined]="true"
                              [label]="'review.askPrescriber' | translate"
                              [loading]="requestingAcknowledgement()"
                              [disabled]="requestingAcknowledgement()"
                              (onClick)="requestAcknowledgement(alternative.alternativeConceptId)"
                            />
                          }
                        }
                      }

                      @if (alternative.alternativeType === 'TherapeuticInterchange') {
                        <!-- The protocol's view of this swap (spec §40): the dose it becomes and the
                             conditions it is allowed under, before anyone records it. -->
                        <div class="review__interchange">
                          @if (interchange(); as ev) {
                            @if (ev.mappedDose !== null) {
                              <p class="review__interchange-dose">
                                {{ 'interchange.doseBecomes' | translate }}
                                <strong dir="ltr">{{ ev.orderedDose }} {{ ev.orderedDoseUnitName }}</strong> →
                                <strong dir="ltr">{{ ev.mappedDose }} {{ ev.mappedDoseUnitName }}</strong>
                                <span class="review__hint">
                                  ({{ (ev.mappedFromExplicitPair ? 'interchange.fromPair' : 'interchange.fromFactor') | translate }})
                                </span>
                              </p>
                            } @else {
                              <p-message severity="warn" [closable]="false">{{ 'interchange.noMappedDose' | translate }}</p-message>
                            }
                            @if (ev.decision === 'Forbidden') {
                              <p-message severity="error" [closable]="false">{{ 'interchange.forbidden' | translate }}</p-message>
                            }
                            @if (ev.unmetConditions.length) {
                              <p-message severity="warn" [closable]="false">
                                {{ 'interchange.outsideProtocol' | translate }}
                                <ul class="review__interchange-unmet">
                                  @for (condition of ev.unmetConditions; track condition) {
                                    <li>{{ condition }}</li>
                                  }
                                </ul>
                              </p-message>
                              <label class="review__field" for="interchange-outside-reason">
                                {{ 'interchange.outsideReason' | translate }} <span aria-hidden="true">*</span>
                                <textarea
                                  id="interchange-outside-reason"
                                  pTextarea
                                  rows="2"
                                  maxlength="1000"
                                  [ngModel]="outsideProtocolReason()"
                                  [ngModelOptions]="{ standalone: true }"
                                  (ngModelChange)="outsideProtocolReason.set($event)"
                                ></textarea>
                              </label>
                            }
                            @if (canRequestAcknowledgement() && ev.decision !== 'Forbidden') {
                              <p-button
                                icon="pi pi-check-square"
                                severity="secondary"
                                [label]="'interchange.record' | translate"
                                [loading]="applyingInterchange()"
                                [disabled]="applyingInterchange() || (ev.unmetConditions.length > 0 && !outsideProtocolReason().trim())"
                                (onClick)="applyInterchange(alternative.alternativeConceptId)"
                              />
                            }
                          } @else {
                            <p class="review__hint">{{ 'common.loading' | translate }}</p>
                          }
                        </div>
                      }
                    </div>
                  }
                  @if (interchangeHistory().length) {
                    <div class="review__interchange-history">
                      <strong>{{ 'interchange.recorded' | translate }}</strong>
                      <ul>
                        @for (record of interchangeHistory(); track record.id) {
                          <li>
                            {{ record.orderedConceptName }} → {{ record.dispensedConceptName }}
                            @if (record.mappedDose !== null) {
                              (<span dir="ltr">{{ record.orderedDose }} → {{ record.mappedDose }}</span>)
                            }
                            · {{ record.appliedByName }} · {{ record.appliedAt | date: 'short' }}
                            @if (record.wasOutsideProtocol) {
                              <p-tag severity="warn" [value]="'interchange.outsideTag' | translate" />
                            }
                          </li>
                        }
                      </ul>
                    </div>
                  }
                }

                <label class="review__field" for="dispense-product">
                  {{ 'products.title' | translate }} <span aria-hidden="true">*</span>
                  <p-select
                    inputId="dispense-product"
                    [ngModel]="selectedProductId()"
                    [ngModelOptions]="{ standalone: true }"
                    (ngModelChange)="onProductChange($event)"
                    [options]="products()"
                    optionLabel="brandNameEn"
                    optionValue="id"
                    appendTo="body"
                  />
                </label>
                <label class="review__field" for="dispense-quantity">
                  {{ 'review.quantity' | translate }} <span aria-hidden="true">*</span>
                  <p-inputnumber
                    inputId="dispense-quantity"
                    [ngModel]="quantity()"
                    [ngModelOptions]="{ standalone: true }"
                    (ngModelChange)="quantity.set($event)"
                    [min]="0.0001"
                    [maxFractionDigits]="4"
                  />
                </label>
                <label class="review__field" for="dispense-checker">
                  {{ 'review.doubleCheck' | translate }}
                  @if (needsDoubleCheck()) {
                    <span aria-hidden="true">*</span>
                  }
                  <p-autocomplete
                    inputId="dispense-checker"
                    [ngModel]="checker()"
                    [ngModelOptions]="{ standalone: true }"
                    (ngModelChange)="onCheckerChange($event)"
                    [suggestions]="witnessSuggestions()"
                    (completeMethod)="searchWitnesses($event)"
                    [forceSelection]="true"
                    [delay]="250"
                    [showClear]="true"
                    fluid
                    optionLabel="name"
                  />
                </label>
              </div>

              @if (needsDoubleCheck()) {
                <p class="review__hint">{{ 'review.doubleCheckHint' | translate }}</p>
              }

              @if (suggestions(); as suggestions) {
                <p class="review__hint">
                  {{ 'review.lotRule.' + suggestions.rule | translate }}
                  · {{ 'review.lotShelfLife' | translate: { required: suggestions.requiredShelfLifeDays, margin: suggestions.shelfLifeMarginDays } }}
                  @if (suggestions.treatmentDurationDays !== null) {
                    · {{ 'review.lotTreatment' | translate: { days: suggestions.treatmentDurationDays } }}
                  }
                </p>
                @if (suggestions.lots.length) {
                  <gl-data-table [items]="suggestions.lots" [columns]="lotColumns()" [lazy]="false" [rowKey]="'stockLotId'" [rowClass]="lotRowClass">
                    <ng-template glCell="lot" let-lot>
                      {{ lot.lotNumber }}
                      @if (lot.isSuggested) {
                        <p-tag severity="success" [value]="'review.suggested' | translate" />
                      }
                      @if (!lot.isEligible) {
                        <p-tag severity="danger" [value]="'review.lotBlocked.' + lot.blockReason | translate: { days: lot.remainingShelfLifeDays }" />
                      }
                    </ng-template>
                    <ng-template glCell="expiry" let-lot>
                      {{ lot.expiryDate || '—' }}
                      @if (lot.remainingShelfLifeDays !== null) {
                        <span class="review__meta">({{ 'review.daysLeft' | translate: { days: lot.remainingShelfLifeDays } }})</span>
                      }
                    </ng-template>
                    <ng-template glCell="available" let-lot>
                      {{ lot.availableQuantity }} <span class="review__meta">= {{ lot.availableDispensingUnits }}</span>
                    </ng-template>
                    <ng-template glCell="action" let-lot>
                      @if (selectedLotId() === lot.stockLotId) {
                        <p-tag severity="info" [value]="'review.selected' | translate" />
                        @if (lotOverride(); as override) {
                          <span class="review__meta">{{ override.reason.nameEn }}</span>
                        }
                      } @else {
                        <p-button
                          [text]="true"
                          [disabled]="!canChooseLot(lot)"
                          [label]="(lot.isSuggested ? 'review.select' : 'review.chooseInstead') | translate"
                          (onClick)="chooseLot(lot)"
                        />
                      }
                    </ng-template>
                  </gl-data-table>
                } @else if (selectedProductId()) {
                  <p-message severity="warn" [closable]="false">{{ 'review.noStock' | translate }}</p-message>
                }
                @if (suggestions.rule === 'SpecificLotRequired' && !selectedLotId()) {
                  <p-message severity="info" [closable]="false">{{ 'review.lotRequired' | translate }}</p-message>
                }
              }

              @if (dispenseError(); as message) {
                <p-message severity="error" [closable]="false">{{ message }}</p-message>
              }

              <div class="review__actions">
                <p-button
                  [loading]="dispensing()"
                  [disabled]="!canSubmitDispense()"
                  [label]="'review.finalizeDispense' | translate"
                  (onClick)="finalizeDispense()"
                />
              </div>

              <p-dialog
                [visible]="overrideDialogVisible()"
                (visibleChange)="overrideDialogVisible.set($event)"
                [modal]="true"
                [style]="{ width: '32rem' }"
                [header]="'review.lotOverrideTitle' | translate"
              >
                @if (pendingLot(); as lot) {
                  <div class="review__form">
                    <p class="review__hint">
                      {{ (lot.isEligible ? 'review.lotOverrideHint' : 'review.lotOverrideShortHint') | translate: { lot: lot.lotNumber, days: lot.remainingShelfLifeDays } }}
                    </p>
                    <his-pharmacy-lookup
                      catalog="reason-lot-override"
                      [label]="'review.lotOverrideReason' | translate"
                      [required]="true"
                      [selected]="overrideReason()"
                      (selectedChange)="overrideReason.set($event)"
                    />
                    <label class="review__field" for="lot-override-comment">
                      {{ 'review.lotOverrideComment' | translate }}
                      <textarea id="lot-override-comment" pTextarea rows="2" [ngModel]="overrideComment()" (ngModelChange)="overrideComment.set($event)" [ngModelOptions]="{ standalone: true }"></textarea>
                    </label>
                    <div class="review__actions">
                      <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="overrideDialogVisible.set(false)" />
                      <p-button [disabled]="!overrideReason()" [label]="'review.confirmLotOverride' | translate" (onClick)="confirmLotOverride()" />
                    </div>
                  </div>
                }
              </p-dialog>
            </section>
          }

          @if (orderId) {
            <his-pharmacy-dose-reconciliation [pharmacyOrderId]="orderId" />
          }

          @if (fulfilment(); as summary) {
            <section class="review__section">
              <h2>{{ 'fulfilment.title' | translate }}</h2>
              <p class="review__hint">{{ 'fulfilment.hint' | translate }}</p>

              <div class="review__grid">
                <div>
                  <span class="review__label">{{ 'fulfilment.dispensed' | translate }}</span>
                  <div>{{ summary.dispensedQuantity }}</div>
                </div>
                <div>
                  <span class="review__label">{{ 'fulfilment.returned' | translate }}</span>
                  <div>{{ summary.returnedQuantity }}</div>
                </div>
                <div>
                  <span class="review__label">{{ 'fulfilment.wasted' | translate }}</span>
                  <div>{{ summary.wastedQuantity }}</div>
                </div>
                <div>
                  <span class="review__label">{{ 'fulfilment.administered' | translate }}</span>
                  <div>{{ summary.givenAdministrations }} / {{ summary.givenAdministrations + summary.scheduledAdministrations }}</div>
                </div>
                <div>
                  <span class="review__label">{{ 'fulfilment.missedOrHeld' | translate }}</span>
                  <div>{{ summary.missedOrHeldAdministrations }}</div>
                </div>
                <div>
                  <span class="review__label">{{ 'fulfilment.nextDue' | translate }}</span>
                  <div>{{ summary.nextScheduledAt || '—' }}</div>
                </div>
              </div>

              @if (summary.hasUndeliveredDispense) {
                <p-message severity="warn" [closable]="false">{{ 'fulfilment.undelivered' | translate }}</p-message>
              }
            </section>
          }

          @if (dispenses().length) {
            <his-pharmacy-review-dispense-history
              [dispenses]="dispenses()"
              [retryingIssue]="retryingIssue()"
              (retryStockIssue)="retryStockIssue($event)"
              (markDelivered)="openDelivery($event)"
              (recordReturn)="openReturn($event)"
              (reverse)="openReversal($event)"
            />
          }

          @if (returns().length) {
            <his-pharmacy-review-returns-history [returns]="returns()" />
          }
        }

        <p-dialog [(visible)]="clarifyVisible" [modal]="true" [style]="{ width: '32rem' }" [header]="'review.raiseClarification' | translate">
          <form [formGroup]="clarifyForm" (ngSubmit)="raiseClarification()" class="review__form">
            <label class="review__field" for="clarify-type">
              {{ 'review.issueType' | translate }}
              <p-select
                inputId="clarify-type"
                formControlName="issueType"
                [options]="issueTypeOptions()"
                optionLabel="label"
                optionValue="value"
                appendTo="body"
              />
            </label>
            <label class="review__field" for="clarify-question">
              {{ 'review.question' | translate }} <span aria-hidden="true">*</span>
              <textarea id="clarify-question" pTextarea rows="3" formControlName="question"></textarea>
            </label>
            <div class="review__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="clarifyVisible.set(false)" />
              <p-button type="submit" [disabled]="clarifyForm.invalid" [label]="'common.save' | translate" />
            </div>
          </form>
        </p-dialog>

        <p-dialog
          [(visible)]="staleOverrideVisible"
          [modal]="true"
          [style]="{ width: '32rem' }"
          [header]="'parameters.override' | translate"
        >
          <p class="review__hint">{{ 'parameters.overrideHint' | translate }}</p>
          <label class="review__field" for="stale-override-reason">
            {{ 'parameters.overrideReason' | translate }} <span aria-hidden="true">*</span>
            <textarea
              pTextarea
              id="stale-override-reason"
              rows="3"
              [ngModel]="staleOverrideDraft()"
              (ngModelChange)="staleOverrideDraft.set($event)"
            ></textarea>
          </label>
          <ng-template #footer>
            <p-button [text]="true" [label]="'common.cancel' | translate" (onClick)="staleOverrideVisible.set(false)" />
            <p-button [disabled]="staleOverrideDraft().trim().length < 10" [label]="'common.confirm' | translate" (onClick)="armStaleOverride()" />
          </ng-template>
        </p-dialog>

        <p-dialog
          [(visible)]="deliveryVisible"
          (onHide)="resetDelivery()"
          [modal]="true"
          [style]="{ width: '32rem' }"
          [header]="'fulfilment.markDelivered' | translate"
        >
          <div class="review__form">
            <label class="review__field" for="delivery-receiver">
              {{ 'fulfilment.receivedBy' | translate }} <span aria-hidden="true">*</span>
              <p-autocomplete
                inputId="delivery-receiver"
                [ngModel]="receiver()"
                [ngModelOptions]="{ standalone: true }"
                (ngModelChange)="onReceiverChange($event)"
                [suggestions]="witnessSuggestions()"
                (completeMethod)="searchWitnesses($event)"
                [forceSelection]="true"
                [delay]="250"
                [showClear]="true"
                fluid
                optionLabel="name"
              />
            </label>
            <div class="review__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="deliveryVisible.set(false)" />
              <p-button [disabled]="!receiver()" [label]="'common.save' | translate" (onClick)="markDelivered()" />
            </div>
          </div>
        </p-dialog>

        <p-dialog
          [(visible)]="reversalVisible"
          (onHide)="resetReversal()"
          [modal]="true"
          [style]="{ width: '36rem' }"
          [header]="'reversal.title' | translate"
        >
          <div class="review__form">
            <p-message severity="warn" [closable]="false">{{ 'reversal.hint' | translate }}</p-message>
            @if (reversalError(); as error) {
              <p-message severity="error" [closable]="false">{{ error }}</p-message>
            }
            <label class="review__field" for="reversal-reason">
              {{ 'reversal.reason' | translate }} <span aria-hidden="true">*</span>
              <textarea
                id="reversal-reason"
                pTextarea
                rows="3"
                maxlength="500"
                [ngModel]="reversalReason()"
                [ngModelOptions]="{ standalone: true }"
                (ngModelChange)="reversalReason.set($event)"
              ></textarea>
            </label>
            @if (reversalNeedsWitness()) {
              <label class="review__field" for="reversal-witness">
                {{ 'reversal.witness' | translate }} <span aria-hidden="true">*</span>
                <p-autocomplete
                  inputId="reversal-witness"
                  [ngModel]="reversalWitness()"
                  [ngModelOptions]="{ standalone: true }"
                  (ngModelChange)="onReversalWitnessChange($event)"
                  [suggestions]="witnessSuggestions()"
                  (completeMethod)="searchWitnesses($event)"
                  [forceSelection]="true"
                  [delay]="250"
                  [showClear]="true"
                  fluid
                  optionLabel="name"
                />
                <span class="review__meta">{{ 'reversal.witnessHint' | translate }}</span>
              </label>
            }
            <div class="review__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="reversalVisible.set(false)" />
              <p-button
                severity="danger"
                [disabled]="!canSubmitReversal() || reversing()"
                [loading]="reversing()"
                [label]="'reversal.confirm' | translate"
                (onClick)="reverseDispense()"
              />
            </div>
          </div>
        </p-dialog>

        <p-dialog
          [(visible)]="returnVisible"
          (onHide)="resetReturn()"
          [modal]="true"
          [style]="{ width: '44rem' }"
          [header]="'returns.record' | translate"
        >
          <div class="review__form">
            <p-message severity="info" [closable]="false">{{ 'returns.hint' | translate }}</p-message>

            @if (returnableLines().length) {
              @for (line of returnableLines(); track line.dispenseLineId) {
                <div class="review__issue">
                  <div>
                    <span class="review__label">{{ line.medicationName }}</span>
                    <div class="review__meta">
                      {{ 'returns.outstanding' | translate }}: {{ line.returnableQuantity }} ·
                      {{ 'review.lot' | translate }} {{ line.lotNumber || '—' }}
                    </div>
                    @if (line.isControlled) {
                      <p-tag severity="danger" [value]="'medications.flags.controlled' | translate" />
                    }
                    @if (!line.canRestock) {
                      <p-tag severity="warn" [value]="'returns.notRestockable' | translate" />

                      @if (line.proposedDisposition) {
                        <span class="review__meta">
                          {{ 'returns.proposed' | translate }}:
                          {{ 'returns.dispositions.' + line.proposedDisposition | translate }}
                        </span>
                      }

                      <!-- Every reason, not only the first: a pharmacist who fixes the packaging
                           wants to see the cold chain is still against them (HIS-093). -->
                      <ul class="review__list">
                        @for (reason of blockingReasons(line); track reason) {
                          <li>{{ 'returns.reasons.' + reason | translate }}</li>
                        }
                      </ul>
                    }
                  </div>
                  <label class="review__field" [for]="'return-qty-' + line.dispenseLineId">
                    {{ 'review.quantity' | translate }}
                    <p-inputnumber
                      [inputId]="'return-qty-' + line.dispenseLineId"
                      [ngModel]="returnQuantity(line.dispenseLineId)"
                      [ngModelOptions]="{ standalone: true }"
                      (ngModelChange)="setReturnQuantity(line.dispenseLineId, $event)"
                      [min]="0"
                      [max]="line.returnableQuantity"
                      [maxFractionDigits]="4"
                    />
                  </label>
                  <label class="review__field" [for]="'return-disp-' + line.dispenseLineId">
                    {{ 'returns.disposition' | translate }}
                    <p-select
                      [inputId]="'return-disp-' + line.dispenseLineId"
                      [ngModel]="returnDisposition(line.dispenseLineId)"
                      [ngModelOptions]="{ standalone: true }"
                      (ngModelChange)="setReturnDisposition(line.dispenseLineId, $event)"
                      [options]="dispositionOptions(line)"
                      optionLabel="label"
                      optionValue="value"
                      appendTo="body"
                    />
                  </label>
                  @if (returnDisposition(line.dispenseLineId) === 'Waste') {
                    <his-pharmacy-lookup
                      catalog="reason-pharmacy-waste"
                      [label]="'returns.wasteReason' | translate"
                      [required]="true"
                      [selected]="returnReason(line.dispenseLineId)"
                      (selectedChange)="setReturnReason(line.dispenseLineId, $event)"
                    />
                  }
                </div>
              }
            } @else {
              <p class="review__meta">{{ 'returns.nothingOutstanding' | translate }}</p>
            }

            @if (returnNeedsWitness()) {
              <label class="review__field" for="return-witness">
                {{ 'returns.witness' | translate }} <span aria-hidden="true">*</span>
                <p-autocomplete
                  inputId="return-witness"
                  [ngModel]="witness()"
                  [ngModelOptions]="{ standalone: true }"
                  (ngModelChange)="onWitnessChange($event)"
                  [suggestions]="witnessSuggestions()"
                  (completeMethod)="searchWitnesses($event)"
                  [forceSelection]="true"
                  [delay]="250"
                  [showClear]="true"
                  fluid
                  optionLabel="name"
                />
                <span class="review__hint">{{ 'returns.witnessHint' | translate }}</span>
              </label>
            }

            @if (returnError(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }

            <div class="review__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="returnVisible.set(false)" />
              <p-button [loading]="returning()" [disabled]="!canSubmitReturn()" [label]="'common.save' | translate" (onClick)="recordReturn()" />
            </div>
          </div>
        </p-dialog>

        <p-dialog [(visible)]="answerVisible" [modal]="true" [style]="{ width: '32rem' }" [header]="'review.answer' | translate">
          <form [formGroup]="answerForm" (ngSubmit)="answerClarification()" class="review__form">
            <label class="review__field" for="answer-response">
              {{ 'review.response' | translate }} <span aria-hidden="true">*</span>
              <textarea id="answer-response" pTextarea rows="3" formControlName="response"></textarea>
            </label>
            <div class="review__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="answerVisible.set(false)" />
              <p-button type="submit" [disabled]="answerForm.invalid" [label]="'common.save' | translate" />
            </div>
          </form>
        </p-dialog>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './order-review.page.scss',
})
export class OrderReviewPage {
  private readonly queueService = inject(QueueService);
  private readonly authorizationService = inject(PharmacyAuthorizationService);
  private readonly cdsService = inject(CdsService);
  private readonly doseSafetyService = inject(DoseSafetyService);
  private readonly stewardshipService = inject(StewardshipService);
  private readonly productService = inject(ProductService);
  private readonly formularyService = inject(FormularyService);
  private readonly locationService = inject(LocationService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly permissionService = inject(PermissionService);

  protected readonly orderId = this.route.snapshot.paramMap.get('id') ?? '';

  protected readonly order = signal<PharmacyQueueItem | null>(null);
  /** Allergy clarifications raised on this order (spec §19; HIS-087). */
  protected readonly allergyClarifications = signal<AllergyClarification[]>([]);

  // ---- Dose safety (spec §20; HIS-088) ----------------------------------------------------------

  /** The calculations kept against this order, newest first. */
  protected readonly calculations = signal<DoseCalculation[]>([]);

  protected readonly latestCalculation = computed(() => this.calculations()[0] ?? null);

  protected readonly calculating = signal(false);

  protected readonly interventionRecorded = signal(false);

  /**
   * The three figures the order cannot state: a prescription's frequency is free text, and an
   * infusion's volume and duration are decisions somebody makes at the counter.
   */
  protected dosesPerDay: number | null = null;
  protected totalVolumeMl: number | null = null;
  protected durationMinutes: number | null = null;

  protected readonly canCalculate = computed(() => this.permissionService.hasPermission('pharmacy:dose-calculations:record'));

  // ---- Antimicrobial stewardship (spec §23; HIS-089) --------------------------------------------

  /** The coded indication; §23 counts indications, so this is never a note. */
  protected readonly indication = signal<PharmacyLookupItem | null>(null);

  protected plannedDurationDays: number | null = null;

  protected readonly courseSaved = signal(false);

  protected readonly canRecordCourse = computed(() => this.permissionService.hasPermission('pharmacy:stewardship:record'));

  protected saveCourse(): void {
    this.stewardshipService
      .recordCourse({
        pharmacyOrderId: this.orderId,
        indicationItemId: this.indication()?.id ?? null,
        plannedDurationDays: this.plannedDurationDays,
      })
      .subscribe({
        next: () => {
          this.courseSaved.set(true);
          this.toastService.success(this.translate.instant('stewardship.courseSaved'));
        },
        error: (error: { message?: string }) =>
          this.toastService.error(error?.message || this.translate.instant('stewardship.courseSaveError')),
      });
  }

  protected readonly canRecordIntervention = computed(() => this.permissionService.hasPermission('pharmacy:interventions:record'));

  protected readonly outcomeTone = outcomeTone;

  protected inputSummary(calc: DoseCalculation): Record<string, unknown> {
    return {
      weight: calc.weightKg ?? '—',
      height: calc.heightCm ?? '—',
      creatinine: calc.serumCreatinineMgDl ?? '—',
      bsa: calc.bodySurfaceAreaM2 ?? '—',
      age: calc.ageYears ?? '—',
    };
  }

  protected calculate(): void {
    this.calculating.set(true);

    this.doseSafetyService
      .record({
        pharmacyOrderId: this.orderId,
        dosesPerDay: this.dosesPerDay,
        totalVolumeMl: this.totalVolumeMl,
        durationMinutes: this.durationMinutes,
      })
      .subscribe({
        next: (calculation) => {
          this.calculations.update((rows) => [calculation, ...rows]);
          this.interventionRecorded.set(false);
          this.calculating.set(false);
        },
        error: (error: { message?: string }) => {
          this.toastService.error(error?.message || this.translate.instant('doseSafety.calculateError'));
          this.calculating.set(false);
        },
      });
  }

  /**
   * Raises the intervention from the calculation that prompted it, with the numbers already in the
   * recommendation -- the pharmacist should not have to retype what the screen just worked out.
   */
  protected recordDoseIntervention(calculation: DoseCalculation): void {
    const order = this.order();

    if (!order) {
      return;
    }

    const recommendation = this.translate.instant('doseSafety.interventionRecommendation', {
      perKg: calculation.dosePerKg ?? '—',
      limit: calculation.maxDosePerKg ?? '—',
      renal: calculation.renalFunctionMlMin ?? '—',
    });

    this.queueService
      .recordIntervention(
        {
          patientId: order.patientId,
          interventionType: calculation.renalFunctionMlMin !== null ? 'RenalAdjustment' : 'DoseAdjustment',
          severity: 'Significant',
          recommendation,
          encounterId: order.encounterId ?? null,
          pharmacyOrderId: order.id,
          medicationConceptId: order.medicationConceptId ?? null,
          notes: calculation.notes,
        },
        `dose-intervention-${calculation.id}`,
      )
      .subscribe({
        next: () => {
          this.interventionRecorded.set(true);
          this.toastService.success(this.translate.instant('doseSafety.interventionRecorded'));
        },
        error: (error: { message?: string }) =>
          this.toastService.error(error?.message || this.translate.instant('doseSafety.interventionError')),
      });
  }

  /** Authorization requests raised against this order (spec §6; HIS-085). */
  protected readonly authorizations = signal<PharmacyAuthorizationRequest[]>([]);

  /** Every version of this clinical order, oldest first (spec §15; HIS-082). */
  protected readonly versions = signal<PharmacyOrderVersion[]>([]);

  /**
   * What a version changed, named rather than merely counted: "v2, dose" is actionable where
   * "amended" is not.
   */
  protected changedFields(version: PharmacyOrderVersion): string {
    const amendment = version.amendment;

    if (!amendment) {
      return '—';
    }

    const parts: string[] = [];

    if (amendment.medicationChanged) {
      parts.push(this.translate.instant('board.amendment.medication'));
    }

    if (amendment.doseChanged) {
      parts.push(this.translate.instant('board.amendment.dose'));
    }

    if (amendment.routeChanged) {
      parts.push(this.translate.instant('board.amendment.route'));
    }

    if (amendment.frequencyChanged) {
      parts.push(this.translate.instant('board.amendment.frequency'));
    }

    if (amendment.scheduleChanged) {
      parts.push(this.translate.instant('board.amendment.schedule'));
    }

    return parts.length ? parts.join(', ') : '—';
  }

  protected readonly versionColumns = computed<DataTableColumn<PharmacyOrderVersion>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'version', header: this.translate.instant('review.versions.version'), alwaysVisible: true, exportable: false },
      { key: 'medication', header: this.translate.instant('queue.medication'), cell: (row) => row.medicationDisplay },
      { key: 'dose', header: this.translate.instant('review.versions.dose'), cell: (row) => row.doseDisplay || '—' },
      { key: 'route', header: this.translate.instant('review.versions.route'), cell: (row) => row.route },
      { key: 'frequency', header: this.translate.instant('review.versions.frequency'), cell: (row) => row.frequencyDisplay || '—' },
      { key: 'changed', header: this.translate.instant('review.versions.changed'), cell: (row) => this.changedFields(row) },
      { key: 'dispensed', header: this.translate.instant('review.versions.dispensed'), cell: (row) => `${row.dispensedQuantity} (${row.dispenseCount})` },
      { key: 'status', header: this.translate.instant('queue.status'), exportable: false },
    ];
  });

  protected readonly versionRowClass = (row: PharmacyOrderVersion): string => (row.isCurrentVersion ? 'review__version--current' : '');

  protected readonly context = signal<VerificationContext | null>(null);
  protected readonly issues = signal<IssueRow[]>([]);
  protected readonly products = signal<MedicationProduct[]>([]);
  protected readonly alternatives = signal<MedicationAlternative[]>([]);
  protected readonly substituting = signal(false);
  protected readonly selectedAlternativeConceptId = signal<string | null>(null);
  protected readonly substitutionReason = signal<PharmacyLookupItem | null>(null);
  /** This order's substitution questions to the prescriber, newest first (spec §40; HIS-097). */
  protected readonly acknowledgements = signal<SubstitutionAcknowledgement[]>([]);
  protected readonly requestingAcknowledgement = signal(false);
  /** The protocol's evaluation of the chosen interchange, and what was already recorded on this order. */
  protected readonly interchange = signal<InterchangeEvaluation | null>(null);
  protected readonly interchangeHistory = signal<InterchangeApplication[]>([]);
  protected readonly outsideProtocolReason = signal('');
  protected readonly applyingInterchange = signal(false);
  private readonly substitutionService = inject(SubstitutionService);
  protected readonly canRequestAcknowledgement = computed(() => this.permissionService.hasPermission('pharmacy:substitution:request'));

  /** The governance row behind the chosen alternative -- it decides whether the prescriber must agree. */
  protected readonly selectedAlternative = computed(() =>
    this.alternatives().find((a) => a.alternativeConceptId === this.selectedAlternativeConceptId()) ?? null,
  );
  protected readonly locations = signal<PharmacyLocation[]>([]);

  // ---- Order handling (spec §15): map an unresolved medication, set priority, route to a location ----
  private readonly medicationService = inject(MedicationService);
  private readonly routingService = inject(PharmacyRoutingService);
  protected readonly rerouteOutcome = signal<RoutingOutcome | null>(null);
  protected readonly canManageOrder = computed(() => this.permissionService.hasPermission('pharmacy:orders:manage'));
  protected readonly priorityOptions: OrderPriority[] = ['Routine', 'Urgent', 'Stat'];
  protected readonly handling = signal(false);
  protected readonly mapConcept = signal<{ id: string; label: string } | null>(null);
  protected readonly conceptSuggestions = signal<{ id: string; label: string }[]>([]);

  protected searchConcepts(event: AutoCompleteCompleteEvent): void {
    this.medicationService.search(event.query.trim() || null, { limit: 20 }).subscribe({
      next: (rows: MedicationConceptLookup[]) =>
        this.conceptSuggestions.set(
          rows.map((c) => ({ id: c.id, label: `${c.genericNameEn}${c.strengthDisplay ? ' ' + c.strengthDisplay : ''} · ${c.doseForm} · ${c.code}` })),
        ),
      error: () => this.conceptSuggestions.set([]),
    });
  }

  /** An explicit pharmacist decision: pharmacy never guesses a medication from its ordered name. */
  protected mapMedication(): void {
    const concept = this.mapConcept();
    if (!concept) {
      return;
    }
    this.handle(this.queueService.resolveMedication(this.orderId, concept.id), 'review.mappedToast');
  }

  protected changePriority(priority: OrderPriority): void {
    if (priority && priority !== this.order()?.priority) {
      this.handle(this.queueService.setPriority(this.orderId, priority), 'review.priorityChangedToast');
    }
  }

  /** The server refuses a location not authorized for a hazardous medicine; its reason is shown. */
  protected changeLocation(locationId: string | null): void {
    if (locationId && locationId !== this.order()?.pharmacyLocationId) {
      this.handle(this.queueService.assignLocation(this.orderId, locationId), 'review.locationChangedToast');
    }
  }

  /** Sends the order through the routing rules again; the engine's reason is shown, matched or not. */
  protected reroute(): void {
    this.handling.set(true);
    this.rerouteOutcome.set(null);
    this.routingService.reroute(this.orderId).subscribe({
      next: (outcome) => {
        this.handling.set(false);
        this.rerouteOutcome.set(outcome);
        if (outcome.pharmacyLocationId) {
          this.toastService.success(this.translate.instant('review.reroutedToast'));
          this.load();
        }
      },
      error: (error: unknown) => {
        this.handling.set(false);
        this.toastService.error((error as { message?: string })?.message || this.translate.instant('review.handlingFailed'));
      },
    });
  }

  protected isClosed(status: string): boolean {
    return CLOSED_ORDER_STATUSES.includes(status);
  }

  private handle(request: ReturnType<QueueService['setPriority']>, successKey: string): void {
    this.handling.set(true);
    request.subscribe({
      next: () => {
        this.handling.set(false);
        this.mapConcept.set(null);
        this.toastService.success(this.translate.instant(successKey));
        this.load();
      },
      error: (error: unknown) => {
        this.handling.set(false);
        this.toastService.error((error as { message?: string })?.message || this.translate.instant('review.handlingFailed'));
        // Put the controls back to what the server holds.
        this.load();
      },
    });
  }
  protected readonly lots = signal<DispensableLot[]>([]);
  /** The policy-applied candidate lots (spec §10; HIS-073). */
  protected readonly suggestions = signal<LotSuggestions | null>(null);
  protected readonly pendingLot = signal<LotSuggestion | null>(null);
  protected readonly overrideDialogVisible = signal(false);
  protected readonly overrideReason = signal<PharmacyLookupItem | null>(null);
  protected readonly overrideComment = signal('');
  /** Set when the selected lot departs from the suggestion: the reason travels with the dispense line. */
  protected readonly lotOverride = signal<{ lotId: string; reason: PharmacyLookupItem; comment: string } | null>(null);
  protected readonly dispenses = signal<Dispense[]>([]);

  protected readonly selectedLocationId = signal<string | null>(null);
  protected readonly selectedProductId = signal<string | null>(null);
  protected readonly selectedLotId = signal<string | null>(null);
  /** Bumped after a dispense so the availability panel re-reads the ledger (HIS-072). */
  protected readonly availabilityRefresh = signal(0);
  protected readonly canSeeStock = computed(() => this.permissionService.hasPermission('pharmacy:stock:read'));
  protected readonly quantity = signal<number | null>(null);

  protected readonly verifying = signal(false);
  protected readonly dispensing = signal(false);
  protected readonly verifyError = signal<string | null>(null);

  /** What the last verification did to the stock (HIS-109); null until one is signed. */
  protected readonly reservationOutcome = signal<VerificationReservation | null>(null);
  protected readonly dispenseError = signal<string | null>(null);
  protected readonly clarifyVisible = signal(false);
  protected readonly answerVisible = signal(false);

  private readonly answeringId = signal<string | null>(null);

  protected readonly fulfilment = signal<OrderFulfilmentReconciliation | null>(null);
  protected readonly returns = signal<PharmacyReturn[]>([]);
  protected readonly returnableLines = signal<ReturnableLine[]>([]);

  /**
   * The reasons worth showing. Controlled is filtered out: it is on the line as its own red tag and
   * is not a reason the quantity cannot be restocked (HIS-093).
   */
  protected blockingReasons(line: ReturnableLine): ReturnIneligibilityReason[] {
    return (line.ineligibilityReasons ?? []).filter((reason) => reason !== 'ControlledSubstance');
  }
  protected readonly returnVisible = signal(false);
  protected readonly returning = signal(false);
  protected readonly returnError = signal<string | null>(null);
  protected readonly witness = signal<PharmacyStaffMember | null>(null);
  protected readonly witnessSuggestions = signal<PharmacyStaffMember[]>([]);

  private readonly returningDispenseId = signal<string | null>(null);
  private readonly returnQuantities = signal<Record<string, number>>({});
  private readonly returnDispositions = signal<Record<string, ReturnDisposition>>({});
  private readonly returnReasons = signal<Record<string, PharmacyLookupItem | null>>({});

  protected readonly canVerify = computed(() => this.permissionService.hasPermission('pharmacy:verification:perform'));
  protected readonly canDispense = computed(() => this.permissionService.hasPermission('pharmacy:dispensing:dispense'));
  protected readonly canPrintLabels = computed(() => this.permissionService.hasPermission('pharmacy:dispense:label'));
  protected readonly canOverrideStale = computed(() => this.permissionService.hasPermission('pharmacy:verify:override-stale-parameters'));

  /** The reason armed for a stale-parameter override; sent with the next verification and cleared after it. */
  protected readonly staleOverrideReason = signal<string | null>(null);
  protected readonly staleOverrideVisible = signal(false);
  protected readonly staleOverrideDraft = signal('');

  protected readonly freshnessTone = freshnessTone;

  protected parameterAgeLabel(parameter: PatientParameter): string {
    if (parameter.freshness === 'Missing') {
      return this.translate.instant('parameters.missing');
    }
    const days = ageInDays(parameter.measuredAt) ?? 0;
    return this.translate.instant(parameter.freshness === 'Fresh' ? 'parameters.ageFresh' : 'parameters.ageStale', { days });
  }

  protected openStaleOverride(): void {
    this.staleOverrideDraft.set(this.staleOverrideReason() ?? '');
    this.staleOverrideVisible.set(true);
  }

  protected armStaleOverride(): void {
    const reason = this.staleOverrideDraft().trim();
    if (reason.length < 10) {
      return;
    }
    this.staleOverrideReason.set(reason);
    this.staleOverrideVisible.set(false);
  }
  protected readonly canReturn = computed(() => this.permissionService.hasPermission('pharmacy:returns:record'));
  protected readonly canDeliver = computed(() => this.permissionService.hasPermission('pharmacy:dispensing:deliver'));

  protected readonly checker = signal<PharmacyStaffMember | null>(null);

  /**
   * Mirrors the server rule (spec §21, §22, §35): a high-alert, controlled or hazardous medication
   * needs a second pharmacist. Shown before submitting rather than after a rejection.
   */
  protected readonly needsDoubleCheck = computed(() => {
    const ctx = this.context();
    return !!ctx && (ctx.isHighAlert || ctx.isControlled || ctx.isHazardous);
  });

  protected readonly deliveryVisible = signal(false);
  protected readonly receiver = signal<PharmacyStaffMember | null>(null);

  private readonly deliveringDispenseId = signal<string | null>(null);

  // ---- Reverse as a correction (HIS-056) ------------------------------------------------------

  protected readonly canReverse = computed(() => this.permissionService.hasPermission('pharmacy:dispense:reverse'));
  protected readonly reversalVisible = signal(false);
  protected readonly reversalReason = signal('');
  protected readonly reversalWitness = signal<PharmacyStaffMember | null>(null);
  protected readonly reversalError = signal<string | null>(null);
  protected readonly reversing = signal(false);
  private readonly reversingDispenseId = signal<string | null>(null);

  /**
   * The server requires a witness whenever a reversed line is controlled. The order's medication is
   * what the dispense filled, so its flag is the one to mirror; the server is still the authority.
   */
  protected readonly reversalNeedsWitness = computed(() => this.context()?.isControlled ?? false);

  protected readonly canSubmitReversal = computed(() => {
    if (!isReversalReasonValid(this.reversalReason())) {
      return false;
    }

    return !this.reversalNeedsWitness() || this.reversalWitness() !== null;
  });

  protected readonly dispositionOptions = (line: ReturnableLine) => {
    this.translate.currentLang();

    // A lot the server will refuse to restock is not offered as a choice; the row already says why.
    return DISPOSITIONS.filter((value) => value !== 'Restock' || line.canRestock).map((value) => ({
      value,
      label: this.translate.instant(`returns.dispositions.${value}`),
    }));
  };

  /**
   * The server requires a witness for controlled medication and for any waste. Mirrored here so the
   * field appears before the user submits, not after a rejection.
   */
  protected readonly returnNeedsWitness = computed(() => {
    const quantities = this.returnQuantities();
    const dispositions = this.returnDispositions();

    return this.returnableLines().some((line) => {
      const quantity = quantities[line.dispenseLineId] ?? 0;
      if (quantity <= 0) {
        return false;
      }

      return line.isControlled || dispositions[line.dispenseLineId] === 'Waste';
    });
  });

  protected readonly canSubmitReturn = computed(() => {
    const quantities = this.returnQuantities();
    const hasQuantity = Object.values(quantities).some((quantity) => quantity > 0);

    if (!hasQuantity) {
      return false;
    }

    if (this.returnNeedsWitness() && !this.witness()) {
      return false;
    }

    const dispositions = this.returnDispositions();
    const reasons = this.returnReasons();

    return this.returnableLines().every((line) => {
      const quantity = quantities[line.dispenseLineId] ?? 0;
      if (quantity <= 0) {
        return true;
      }

      return dispositions[line.dispenseLineId] !== 'Waste' || !!reasons[line.dispenseLineId];
    });
  });

  protected readonly verifyForm = this.formBuilder.nonNullable.group({
    outcome: ['Verified' as VerificationOutcome, Validators.required],
    notes: [''],
    decisionSupportDegraded: [false],
  });

  protected readonly clarifyForm = this.formBuilder.nonNullable.group({
    issueType: ['DoseOutOfRange' as VerificationIssueType, Validators.required],
    question: ['', Validators.required],
  });

  protected readonly answerForm = this.formBuilder.nonNullable.group({
    response: ['', Validators.required],
  });

  protected readonly outcomeOptions = computed(() => {
    this.translate.currentLang();
    return OUTCOMES.map((value) => ({ value, label: this.translate.instant(`review.outcomes.${value}`) }));
  });

  protected readonly issueTypeOptions = computed(() => {
    this.translate.currentLang();
    return ISSUE_TYPES.map((value) => ({ value, label: this.translate.instant(`review.issueTypes.${value}`) }));
  });

  protected readonly severityOptions = computed(() => {
    this.translate.currentLang();
    return SEVERITIES.map((value) => ({ value, label: this.translate.instant(`review.severities.${value}`) }));
  });

  protected readonly canSubmitDispense = computed(() => {
    const ready = !!this.selectedLocationId() && !!this.selectedProductId() && (this.quantity() ?? 0) > 0;

    return ready && (!this.needsDoubleCheck() || !!this.checker());
  });

  constructor() {
    this.load();

    this.locationService.list({ isActive: true }).subscribe({
      next: (rows) => this.locations.set(rows),
      error: () => this.locations.set([]),
    });
  }

  protected severityTone(severity: VerificationIssueSeverity): 'danger' | 'warn' | 'info' | 'secondary' {
    switch (severity) {
      case 'Contraindicated':
        return 'danger';
      case 'Significant':
        return 'warn';
      case 'Monitor':
        return 'info';
      default:
        return 'secondary';
    }
  }

  protected readonly findingColumns = computed<DataTableColumn<DecisionSupportFinding>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'issueType', header: this.translate.instant('review.issueType'), alwaysVisible: true, cell: (row) => this.translate.instant('review.issueTypes.' + row.issueType) },
      { key: 'severity', header: this.translate.instant('review.severity'), exportable: false },
      { key: 'message', header: this.translate.instant('decisionSupport.message'), exportable: false },
      { key: 'source', header: this.translate.instant('decisionSupport.source'), cell: (row) => `${row.ruleSource} v${row.ruleVersion}` },
    ];
  });

  protected readonly findingRowActions = computed<DataTableRowAction<DecisionSupportFinding>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-check',
        label: this.translate.instant('decisionSupport.accept'),
        visible: () => this.canVerify(),
        onClick: (row) => this.acceptFinding(row),
      },
    ];
  });

  /**
   * Copies a knowledge-base finding into the pharmacist's own findings so it is reviewed and, if
   * proceeded with, overridden explicitly. The alert is never auto-accepted -- consuming it is a
   * clinical act (spec §17).
   */
  protected acceptFinding(finding: DecisionSupportFinding): void {
    this.issues.update((rows) => [
      ...rows,
      {
        issueType: finding.issueType,
        severity: finding.severity,
        detail: finding.message,
        override: false,
        overrideReason: null,
        overrideNotes: '',
      },
    ]);
  }

  protected onCheckerChange(value: PharmacyStaffMember | string | null): void {
    this.checker.set(typeof value === 'string' ? null : value);
  }

  protected requiresOverrideReason(severity: VerificationIssueSeverity): boolean {
    return severity === 'Significant' || severity === 'Contraindicated';
  }

  protected addIssue(): void {
    this.issues.update((rows) => [
      ...rows,
      { issueType: 'Other', severity: 'Informational', detail: '', override: false, overrideReason: null, overrideNotes: '' },
    ]);
  }

  protected updateIssue(index: number, patch: Partial<IssueRow>): void {
    this.issues.update((rows) => rows.map((row, i) => (i === index ? { ...row, ...patch } : row)));
  }

  protected removeIssue(index: number): void {
    this.issues.update((rows) => rows.filter((_, i) => i !== index));
  }

  protected onLocationChange(locationId: string | null): void {
    this.selectedLocationId.set(locationId);
    this.loadLots();
  }

  /** A lot picked on the availability panel is the lot to dispense from -- the same choice the lot table offers. */
  protected onAvailabilityLotSelected(lot: EligibleLotAvailability): void {
    const candidate = this.suggestions()?.lots.find((l) => l.stockLotId === lot.stockLotId);
    if (candidate) {
      this.chooseLot(candidate);
    } else {
      this.selectedLotId.set(lot.stockLotId);
    }
  }

  protected onProductChange(productId: string | null): void {
    this.selectedProductId.set(productId);
    this.selectedLotId.set(null);
    this.loadLots();
  }

  protected returnQuantity(dispenseLineId: string): number {
    return this.returnQuantities()[dispenseLineId] ?? 0;
  }

  protected setReturnQuantity(dispenseLineId: string, quantity: number | null): void {
    this.returnQuantities.update((current) => ({ ...current, [dispenseLineId]: quantity ?? 0 }));
  }

  protected returnDisposition(dispenseLineId: string): ReturnDisposition {
    return this.returnDispositions()[dispenseLineId] ?? 'Restock';
  }

  protected setReturnDisposition(dispenseLineId: string, disposition: ReturnDisposition): void {
    this.returnDispositions.update((current) => ({ ...current, [dispenseLineId]: disposition }));
  }

  protected returnReason(dispenseLineId: string): PharmacyLookupItem | null {
    return this.returnReasons()[dispenseLineId] ?? null;
  }

  protected setReturnReason(dispenseLineId: string, reason: PharmacyLookupItem | null): void {
    this.returnReasons.update((current) => ({ ...current, [dispenseLineId]: reason }));
  }

  protected openDelivery(dispense: Dispense): void {
    this.resetDelivery();
    this.deliveringDispenseId.set(dispense.id);
    this.deliveryVisible.set(true);
  }

  protected resetDelivery(): void {
    this.receiver.set(null);
    this.deliveringDispenseId.set(null);
  }

  protected onReceiverChange(value: PharmacyStaffMember | string | null): void {
    this.receiver.set(typeof value === 'string' ? null : value);
  }

  protected markDelivered(): void {
    const dispenseId = this.deliveringDispenseId();
    const receiver = this.receiver();

    if (!dispenseId || !receiver) {
      return;
    }

    this.queueService.markDelivered(dispenseId, receiver.id, null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('fulfilment.deliveredToast'));
        this.deliveryVisible.set(false);
        this.resetDelivery();
        this.load();
      },
      error: (error: { message?: string }) =>
        this.toastService.error(writeErrorMessage(this.translate, error, this.translate.instant('fulfilment.deliverError')) ?? ''),
    });
  }

  protected readonly retryingIssue = signal(false);

  /** Re-sends the refused lines under the same idempotency keys; the answer is the dispense as it now stands (HIS-075). */
  protected retryStockIssue(dispense: Dispense): void {
    this.retryingIssue.set(true);
    this.queueService.retryStockIssue(dispense.id).subscribe({
      next: (updated) => {
        this.retryingIssue.set(false);
        if (updated.status === 'StockIssuePending') {
          this.toastService.warning(this.translate.instant('review.stockIssuePendingToast', { error: updated.stockCommitError ?? '' }));
        } else {
          this.toastService.success(this.translate.instant('review.stockIssueRetried'));
        }
        this.availabilityRefresh.update((n) => n + 1);
        this.load();
      },
      error: (error: { message?: string }) => {
        this.retryingIssue.set(false);
        this.toastService.error(error?.message || this.translate.instant('review.stockIssueRetryError'));
      },
    });
  }

  protected openReversal(dispense: Dispense): void {
    this.resetReversal();
    this.reversingDispenseId.set(dispense.id);
    this.reversalVisible.set(true);
  }

  protected resetReversal(): void {
    this.reversalReason.set('');
    this.reversalWitness.set(null);
    this.reversalError.set(null);
    this.reversing.set(false);
    this.reversingDispenseId.set(null);
  }

  protected onReversalWitnessChange(value: PharmacyStaffMember | string | null): void {
    this.reversalWitness.set(typeof value === 'string' ? null : value);
  }

  protected reverseDispense(): void {
    const dispenseId = this.reversingDispenseId();

    if (!dispenseId || !this.canSubmitReversal()) {
      return;
    }

    this.reversing.set(true);
    this.reversalError.set(null);

    this.queueService
      .reverseDispense(dispenseId, {
        reason: this.reversalReason().trim(),
        witnessUserId: this.reversalNeedsWitness() ? (this.reversalWitness()?.id ?? null) : null,
      })
      .subscribe({
        next: (reversal) => {
          this.toastService.success(this.translate.instant('reversal.done', { quantity: reversal.restoredQuantity }));
          this.reversalVisible.set(false);
          this.resetReversal();
          this.load();
        },
        error: (error: { error?: { detail?: string }; message?: string }) => {
          this.reversing.set(false);
          this.reversalError.set(error?.error?.detail || error?.message || this.translate.instant('reversal.error'));
        },
      });
  }

  protected searchWitnesses(event: AutoCompleteCompleteEvent): void {
    this.queueService.searchStaff(event.query).subscribe({
      next: (rows) => this.witnessSuggestions.set(rows),
      error: () => this.witnessSuggestions.set([]),
    });
  }

  protected onWitnessChange(value: PharmacyStaffMember | string | null): void {
    this.witness.set(typeof value === 'string' ? null : value);
  }

  protected openReturn(dispense: Dispense): void {
    this.resetReturn();
    this.returningDispenseId.set(dispense.id);

    this.queueService.returnableLines(dispense.id).subscribe({
      next: (lines) => {
        this.returnableLines.set(lines);
        // Default each line to the disposition the server would actually accept.
        this.returnDispositions.set(
          Object.fromEntries(lines.map((line) => [line.dispenseLineId, line.canRestock ? 'Restock' : 'Waste'])),
        );
        this.returnVisible.set(true);
      },
      error: (error: { message?: string }) =>
        this.toastService.error(error?.message || this.translate.instant('returns.loadError')),
    });
  }

  protected resetReturn(): void {
    this.returnError.set(null);
    this.returnableLines.set([]);
    this.returnQuantities.set({});
    this.returnDispositions.set({});
    this.returnReasons.set({});
    this.witness.set(null);
    this.witnessSuggestions.set([]);
    this.returningDispenseId.set(null);
  }

  protected recordReturn(): void {
    const dispenseId = this.returningDispenseId();
    if (!dispenseId || !this.canSubmitReturn()) {
      return;
    }

    const quantities = this.returnQuantities();
    const dispositions = this.returnDispositions();
    const reasons = this.returnReasons();

    const lines = this.returnableLines()
      .filter((line) => (quantities[line.dispenseLineId] ?? 0) > 0)
      .map((line) => ({
        dispenseLineId: line.dispenseLineId,
        quantity: quantities[line.dispenseLineId],
        disposition: dispositions[line.dispenseLineId] ?? 'Restock',
        dispositionReasonItemId: reasons[line.dispenseLineId]?.id ?? null,
        notes: null,
      }));

    this.returnError.set(null);
    this.returning.set(true);

    this.queueService
      .recordReturn(
        { dispenseId, lines, witnessUserId: this.witness()?.id ?? null, reasonItemId: null, notes: null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('returns.recordedToast'));
          this.returning.set(false);
          this.returnVisible.set(false);
          this.resetReturn();
          this.load();
        },
        error: (error: { message?: string }) => {
          this.returnError.set(error?.message || this.translate.instant('returns.saveError'));
          this.returning.set(false);
        },
      });
  }

  protected verify(): void {
    const order = this.order();
    if (!order) {
      return;
    }

    const value = this.verifyForm.getRawValue();
    const issues: VerificationIssueInput[] = this.issues().map((row) => ({
      issueType: row.issueType,
      severity: row.severity,
      detail: row.detail || null,
      relatedMedicationConceptId: null,
      override: row.override,
      overrideReasonItemId: row.overrideReason?.id ?? null,
      overrideNotes: row.overrideNotes || null,
    }));

    this.verifyError.set(null);
    this.verifying.set(true);

    this.queueService
      .verify(
        {
          pharmacyOrderId: order.id,
          // Sent back so the server can refuse a review of text that changed underneath us.
          orderVersion: order.orderVersion,
          outcome: value.outcome,
          notes: value.notes || null,
          decisionSupportDegraded: value.decisionSupportDegraded,
          issues,
          overrideStaleParameters: this.staleOverrideReason() !== null,
          staleParameterOverrideReason: this.staleOverrideReason(),
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (result) => {
          this.toastService.success(this.translate.instant('review.verifiedToast'));

          // What the hold did (HIS-109). Verification never fails for want of stock, so a refused
          // hold is not an error -- but a pharmacist who is not told finds out at the shelf.
          this.reservationOutcome.set(result.reservation);
          this.verifying.set(false);
          this.issues.set([]);
          this.staleOverrideReason.set(null);
          this.load();
        },
        error: (error: unknown) => {
          // errorInterceptor normalises to AppError, whose title and detail are top level -- this
          // used to read error.error.title, the raw HttpErrorResponse shape that never gets here,
          // so the stale-parameter branch could not fire at all (HIS-128).
          const problem = isAppError(error) ? error : null;

          this.verifyError.set(
            problem?.title === 'PharmacyVerification.ParametersStale'
              ? (problem.detail ?? this.translate.instant('parameters.blocked'))
              : writeErrorMessage(this.translate, error, this.translate.instant('review.verifyError')),
          );
          this.verifying.set(false);
        },
      });
  }

  protected raiseClarification(): void {
    const order = this.order();
    const value = this.clarifyForm.getRawValue();

    if (!order || this.clarifyForm.invalid) {
      return;
    }

    this.queueService.raiseClarification(order.id, value.issueType, value.question, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('review.clarificationRaisedToast'));
        this.clarifyVisible.set(false);
        this.clarifyForm.reset({ issueType: 'DoseOutOfRange', question: '' });
        this.load();
      },
      error: (error: { message?: string }) =>
        this.toastService.error(writeErrorMessage(this.translate, error, this.translate.instant('review.clarificationError')) ?? ''),
    });
  }

  protected openAnswer(clarificationId: string): void {
    this.answeringId.set(clarificationId);
    this.answerForm.reset({ response: '' });
    this.answerVisible.set(true);
  }

  protected readonly clarificationColumns = computed<DataTableColumn<PrescriberClarification>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'issueType', header: this.translate.instant('review.issueType'), alwaysVisible: true, cell: (row) => this.translate.instant('review.issueTypes.' + row.issueType) },
      { key: 'question', header: this.translate.instant('review.question'), cell: (row) => row.question },
      { key: 'raisedBy', header: this.translate.instant('review.raisedBy'), cell: (row) => row.raisedByName },
    ];
  });

  protected readonly clarificationRowActions = computed<DataTableRowAction<PrescriberClarification>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-reply',
        label: this.translate.instant('review.answer'),
        visible: () => this.canVerify(),
        onClick: (row) => this.openAnswer(row.id),
      },
    ];
  });

  protected answerClarification(): void {
    const id = this.answeringId();
    const value = this.answerForm.getRawValue();

    if (!id || this.answerForm.invalid) {
      return;
    }

    this.queueService.answerClarification(id, value.response).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('review.clarificationAnsweredToast'));
        this.answerVisible.set(false);
        this.load();
      },
      error: (error: { message?: string }) =>
        this.toastService.error(writeErrorMessage(this.translate, error, this.translate.instant('review.clarificationError')) ?? ''),
    });
  }

  /**
   * Switches the product list between the ordered medication and its approved alternatives (spec §40).
   * Only governed alternatives are offered, because only those can actually be dispensed.
   */
  protected toggleSubstitution(): void {
    const substituting = !this.substituting();

    this.substituting.set(substituting);
    this.selectedProductId.set(null);
    this.selectedLotId.set(null);
    this.substitutionReason.set(null);
    this.selectedAlternativeConceptId.set(null);

    if (!substituting) {
      this.loadProductsFor(this.order()?.medicationConceptId ?? null);
    } else {
      this.products.set([]);
    }
  }

  protected onAlternativeChange(conceptId: string | null): void {
    this.selectedAlternativeConceptId.set(conceptId);
    this.selectedProductId.set(null);
    this.selectedLotId.set(null);
    this.loadProductsFor(conceptId);
    this.evaluateInterchange(conceptId);
  }

  /** The newest question about swapping to this medicine on this order, if one was asked. */
  protected acknowledgementFor(conceptId: string): SubstitutionAcknowledgement | null {
    return this.acknowledgements().find((a) => a.proposedConceptId === conceptId) ?? null;
  }

  protected requestAcknowledgement(conceptId: string): void {
    this.requestingAcknowledgement.set(true);
    this.substitutionService.request(this.orderId, conceptId, this.substitutionReason()?.id ?? null).subscribe({
      next: () => {
        this.requestingAcknowledgement.set(false);
        this.toastService.success(this.translate.instant('review.askedPrescriberToast'));
        this.loadAcknowledgements();
      },
      error: (error: unknown) => {
        this.requestingAcknowledgement.set(false);
        this.toastService.error((error as { message?: string })?.message || this.translate.instant('review.handlingFailed'));
      },
    });
  }

  private evaluateInterchange(conceptId: string | null): void {
    this.interchange.set(null);
    this.outsideProtocolReason.set('');
    const alternative = this.alternatives().find((a) => a.alternativeConceptId === conceptId);

    if (!conceptId || alternative?.alternativeType !== 'TherapeuticInterchange') {
      return;
    }

    this.substitutionService.evaluateInterchange(this.orderId, conceptId).subscribe({
      next: (evaluation) => this.interchange.set(evaluation),
      error: () => this.interchange.set(null),
    });
  }

  protected applyInterchange(conceptId: string): void {
    this.applyingInterchange.set(true);
    this.substitutionService
      .applyInterchange(this.orderId, conceptId, this.substitutionReason()?.id ?? null, this.outsideProtocolReason().trim() || null)
      .subscribe({
        next: () => {
          this.applyingInterchange.set(false);
          this.toastService.success(this.translate.instant('interchange.recordedToast'));
          this.loadInterchangeHistory();
        },
        error: (error: unknown) => {
          this.applyingInterchange.set(false);
          // "Awaiting the prescriber" raised the request on the way: show the answer panel's new state.
          this.loadAcknowledgements();
          this.toastService.error((error as { message?: string })?.message || this.translate.instant('review.handlingFailed'));
        },
      });
  }

  private loadInterchangeHistory(): void {
    this.substitutionService.orderInterchanges(this.orderId).subscribe({
      next: (rows) => this.interchangeHistory.set(rows),
      error: () => this.interchangeHistory.set([]),
    });
  }

  private loadAcknowledgements(): void {
    this.substitutionService.acknowledgements(this.orderId, false).subscribe({
      next: (rows) => this.acknowledgements.set([...rows].sort((a, b) => b.requestedAt.localeCompare(a.requestedAt))),
      error: () => this.acknowledgements.set([]),
    });
  }

  private loadProductsFor(medicationConceptId: string | null): void {
    if (!medicationConceptId) {
      this.products.set([]);
      return;
    }

    this.productService.list({ medicationConceptId, isActive: true }).subscribe({
      next: (rows) => this.products.set(rows),
      error: () => this.products.set([]),
    });
  }

  protected finalizeDispense(): void {
    const order = this.order();
    const locationId = this.selectedLocationId();
    const productId = this.selectedProductId();
    const quantity = this.quantity();

    if (!order || !locationId || !productId || !quantity) {
      return;
    }

    // Mirrors the server rule: a substitution needs a coded reason, and the prescriber's agreement
    // when the governance row says so.
    if (this.substituting()) {
      if (!this.substitutionReason()) {
        this.dispenseError.set(this.translate.instant('review.substitutionReasonRequired'));
        return;
      }

      const alternative = this.selectedAlternative();
      if (alternative?.requiresPrescriberApproval && this.acknowledgementFor(alternative.alternativeConceptId)?.status !== 'Acknowledged') {
        this.dispenseError.set(this.translate.instant('review.substitutionApprovalRequired'));
        return;
      }
    }

    this.dispenseError.set(null);
    this.dispensing.set(true);

    this.queueService
      .finalizeDispense(
        {
          pharmacyOrderId: order.id,
          pharmacyLocationId: locationId,
          lines: [
            {
              medicationProductId: productId,
              quantity,
              stockLotId: this.selectedLotId(),
              lotOverrideReasonItemId: this.lotOverride()?.lotId === this.selectedLotId() ? (this.lotOverride()?.reason.id ?? null) : null,
              lotOverrideComment: this.lotOverride()?.lotId === this.selectedLotId() ? (this.lotOverride()?.comment || null) : null,
              substitutionReasonItemId: this.substituting() ? (this.substitutionReason()?.id ?? null) : null,
              substitutionApprovedByUserId: null,
            },
          ],
          checkedByUserId: this.checker()?.id ?? null,
          notes: null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: ({ id }) => {
          // A refusal by Inventory is not a failure of the command (spec §24; HIS-075): the dispense
          // is on record, pending, and the pharmacist is told so rather than shown "dispensed".
          this.queueService.dispense(id).subscribe({
            next: (dispense) =>
              dispense.status === 'StockIssuePending'
                ? this.toastService.warning(this.translate.instant('review.stockIssuePendingToast', { error: dispense.stockCommitError ?? '' }))
                : this.toastService.success(this.translate.instant('review.dispensedToast')),
            error: () => this.toastService.success(this.translate.instant('review.dispensedToast')),
          });
          this.dispensing.set(false);
          this.quantity.set(null);
          this.selectedLotId.set(null);
          this.availabilityRefresh.update((n) => n + 1);
          this.checker.set(null);
          this.substituting.set(false);
          this.selectedAlternativeConceptId.set(null);
          this.substitutionReason.set(null);
          this.load();
        },
        error: (error: { message?: string }) => {
          // The server's refusal names the actual blocker -- expired lot, no stock, stale
          // verification -- and that is exactly what the pharmacist needs to read.
          this.dispenseError.set(error?.message || this.translate.instant('review.dispenseError'));
          this.dispensing.set(false);
        },
      });
  }

  private load(): void {
    this.queueService.versions(this.orderId).subscribe({
      next: (rows) => this.versions.set(rows),
      error: () => this.versions.set([]),
    });

    this.authorizationService.list({ pharmacyOrderId: this.orderId }).subscribe({
      next: (rows) => this.authorizations.set(rows),
      error: () => this.authorizations.set([]),
    });

    this.cdsService.allergyClarifications(this.orderId).subscribe({
      next: (rows) => this.allergyClarifications.set(rows),
      error: () => this.allergyClarifications.set([]),
    });

    this.doseSafetyService.calculations(this.orderId).subscribe({
      next: (rows) => this.calculations.set(rows),
      error: () => this.calculations.set([]),
    });

    this.queueService.get(this.orderId).subscribe({
      next: (order) => {
        this.order.set(order);

        if (order.medicationConceptId) {
          this.loadAcknowledgements();
          this.loadInterchangeHistory();
          this.formularyService.listAlternatives(order.medicationConceptId).subscribe({
            next: (rows) => this.alternatives.set(rows.filter((a) => a.isActive)),
            error: () => this.alternatives.set([]),
          });

          this.productService.list({ medicationConceptId: order.medicationConceptId, isActive: true }).subscribe({
            next: (rows) => {
              this.products.set(rows);
              const preferred = rows.find((row) => row.isPreferred) ?? rows[0];
              if (preferred && !this.selectedProductId()) {
                this.selectedProductId.set(preferred.id);
                this.loadLots();
              }
            },
            error: () => this.products.set([]),
          });
        }

        if (order.pharmacyLocationId && !this.selectedLocationId()) {
          this.selectedLocationId.set(order.pharmacyLocationId);
          this.loadLots();
        }
      },
      error: () => this.toastService.error(this.translate.instant('review.loadError')),
    });

    this.queueService.verificationContext(this.orderId).subscribe({
      next: (context) => this.context.set(context),
      error: () => this.toastService.error(this.translate.instant('review.loadError')),
    });

    this.queueService.dispenses({ pharmacyOrderId: this.orderId }).subscribe({
      next: (rows) => this.dispenses.set(rows),
      error: () => this.dispenses.set([]),
    });

    this.queueService.fulfilment(this.orderId).subscribe({
      next: (summary) => this.fulfilment.set(summary),
      error: () => this.fulfilment.set(null),
    });

    this.queueService.returns({ patientId: undefined }).subscribe({
      next: (rows) => this.returns.set(rows.filter((row) => row.pharmacyOrderId === this.orderId)),
      error: () => this.returns.set([]),
    });
  }

  private loadLots(): void {
    const productId = this.selectedProductId();
    const locationId = this.selectedLocationId();

    if (!productId || !locationId) {
      this.lots.set([]);
      return;
    }

    this.lotOverride.set(null);
    this.queueService.suggestLots(productId, locationId, this.orderId).subscribe({
      next: (suggestions) => {
        this.suggestions.set(suggestions);
        this.lots.set(suggestions.lots.map((lot) => ({
          stockLotId: lot.stockLotId,
          lotNumber: lot.lotNumber,
          expiryDate: lot.expiryDate,
          availableQuantity: lot.availableQuantity,
          isFefoSuggestion: lot.isSuggested,
        })));
        // Pre-select the suggestion so the default action is the policy's one; another lot is a
        // deliberate choice with a reason (spec §10). A specific-lot rule pre-selects nothing.
        if (suggestions.suggestedStockLotId && !this.selectedLotId()) {
          this.selectedLotId.set(suggestions.suggestedStockLotId);
        }
      },
      error: () => {
        this.suggestions.set(null);
        this.lots.set([]);
      },
    });
  }

  protected readonly lotColumns = computed<DataTableColumn<LotSuggestion>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'rank', header: '#', alwaysVisible: true, cell: (row) => String(row.rank) },
      { key: 'lot', header: this.translate.instant('review.lot'), exportable: false },
      { key: 'expiry', header: this.translate.instant('review.expiry'), exportable: false },
      { key: 'manufacturer', header: this.translate.instant('review.manufacturer'), cell: (row) => row.manufacturerName || '—' },
      { key: 'available', header: this.translate.instant('review.available'), exportable: false },
      { key: 'action', header: this.translate.instant('common.actions'), exportable: false },
    ];
  });

  protected readonly lotRowClass = (row: LotSuggestion): string =>
    [!row.isEligible ? 'review__lot--blocked' : '', this.selectedLotId() === row.stockLotId ? 'review__lot--selected' : '']
      .filter(Boolean)
      .join(' ');

  /** A blocked lot can be chosen only when policy allows the short-shelf-life override; a non-suggested eligible lot only when lot overrides are allowed. */
  protected canChooseLot(lot: LotSuggestion): boolean {
    const s = this.suggestions();
    if (!s) {
      return false;
    }
    if (!lot.isEligible) {
      return s.allowShortShelfLifeOverride;
    }
    return lot.isSuggested || s.rule === 'SpecificLotRequired' || s.allowLotOverride;
  }

  protected chooseLot(lot: LotSuggestion): void {
    const s = this.suggestions();
    const isOverride = !!s && s.suggestedStockLotId !== null && (lot.stockLotId !== s.suggestedStockLotId || !lot.isEligible);

    if (!isOverride) {
      this.lotOverride.set(null);
      this.selectedLotId.set(lot.stockLotId);
      return;
    }

    this.pendingLot.set(lot);
    this.overrideReason.set(null);
    this.overrideComment.set('');
    this.overrideDialogVisible.set(true);
  }

  protected confirmLotOverride(): void {
    const lot = this.pendingLot();
    const reason = this.overrideReason();
    if (!lot || !reason) {
      return;
    }

    this.lotOverride.set({ lotId: lot.stockLotId, reason, comment: this.overrideComment().trim() });
    this.selectedLotId.set(lot.stockLotId);
    this.overrideDialogVisible.set(false);
    this.pendingLot.set(null);
  }
}

/** The statuses the server treats as closed (`PharmacyOrder.IsClosed`): where they were handled is history. */
const CLOSED_ORDER_STATUSES: readonly string[] = ['Dispensed', 'Cancelled', 'Rejected', 'Discontinued', 'Superseded'];
