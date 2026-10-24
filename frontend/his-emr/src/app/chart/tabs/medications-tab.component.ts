import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, PermissionService, ToastService, localDateKey } from '@greenland/his-shared';
import {
  MEDICATION_FORWARD_STATUS_OPTIONS,
  MEDICATION_ROUTE_OPTIONS,
  MEDICATION_SOURCE_OPTIONS,
  MedicationOrder,
  MedicationOrderPharmacyStatus,
  MedicationOrderStatus,
  MedicationRoute,
  MedicationSource,
} from '../../medication-orders/medication-order.models';
import { MedicationOrderService, PrescribingPreflight } from '../../medication-orders/medication-order.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { EmrEnumPipe } from '../../shared/enum-label';
import { localDay } from '../../shared/local-time';

/**
 * Screens 10 and 11 -- the medication list and prescribing. What the patient is on right now is
 * the whole point of this screen, so it leads and is separated by setting (inpatient / outpatient
 * / home); held drugs are called out separately because "held" is not "stopped"; everything that
 * has ended is history (spec §19, §79).
 *
 * Prescribing opens on demand and shows the active list beside it, so a duplicate is visible while
 * it is being written rather than after it is filed. Every clinical value -- drug, dose unit,
 * frequency, indication, discontinuation reason -- comes from the catalog, with a documented free
 * text fallback (structured-data policy).
 */
@Component({
  selector: 'his-emr-medications-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrEnumPipe, TranslatePipe, 
    InputTextModule,
    ReactiveFormsModule,
    ButtonComponent,
    InputComponent,
    SlicePipe,
    SelectModule,
    TableModule,
    ClinicalLookupComponent,
    SectionCardComponent,
    StatusBadgeComponent,
    EmptyStateComponent,
  ],
  template: `
    <div class="medications-tab">
      <his-emr-section
        [heading]="'emr.s.activeMedications2' | translate"
        [count]="activeMedications().length"
        [subtitle]="'emr.s.checkThisListBeforePrescribing' | translate"
      >
        @if (canPrescribeMedication()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? ('emr.s.cancel' | translate) : ('emr.s.prescribe' | translate) }}
          </gl-button>
        }

        @if (formOpen()) {
          @if (encounters().length === 0) {
            <p class="medications-tab__gap-notice">
              {{ 'emr.s.aPrescriptionBelongsToAnEncounterOpenAnEncou' | translate }}
            </p>
          } @else {
            <form class="medications-tab__inline-form" [formGroup]="form" (ngSubmit)="prescribe()">
              <label class="medications-tab__field" for="medications-tab-encounter">
                {{ 'emr.s.encounter' | translate }}
                <p-select
                  inputId="medications-tab-encounter"
                  formControlName="encounterId"
                  [options]="encounterOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'emr.s.selectEncounter' | translate"
                />
              </label>

              <his-emr-clinical-lookup
                [source]="medicationSource"
                [label]="'emr.s.medication' | translate"
                [required]="true"
                [item]="medicationItem()"
                (itemChange)="onMedicationPicked($event)"
              />
              @if (!medicationItem()) {
                <gl-input [label]="'emr.s.medicationNameOtherNotInFormulary' | translate" formControlName="medicationName" />
                <gl-input [label]="'emr.s.genericName' | translate" formControlName="genericName" />
                <gl-input [label]="'emr.s.strength' | translate" formControlName="strength" />
              }

              @if (duplicateWarning(); as warning) {
                <p class="medications-tab__gap-notice">{{ warning }}</p>
              }

              @if (preflight(); as check) {
                <div class="medications-tab__preflight">
                  @for (finding of check.findings; track finding.message) {
                    <p
                      class="medications-tab__preflight-finding"
                      [class.medications-tab__preflight-finding--critical]="finding.severity === 'Critical'"
                    >
                      <his-emr-status-badge [value]="finding.severity" kind="severity" />
                      {{ finding.message }} — {{ finding.recommendation }}
                    </p>
                  }

                  @if (check.formulary; as formulary) {
                    @if (formulary.status !== 'Formulary') {
                      <p class="medications-tab__preflight-finding">
                        <his-emr-status-badge [value]="formulary.status" />
                        {{ formularyNotice(formulary.status) }}
                        @if (formulary.requiresApproval) {
                          {{ 'emr.s.approvalRequiredBeforeDispense' | translate }}
                        }
                      </p>
                      @for (restriction of formulary.restrictions; track restriction.restrictionType) {
                        <p class="medications-tab__preflight-detail">
                          {{ 'emr.s.restrictionDetail' | translate: { type: restriction.restrictionType } }}{{ restriction.detail ? ': ' + restriction.detail : '' }}
                        </p>
                      }
                    }
                  } @else if (check.resolvesToPharmacyConcept) {
                    <p class="medications-tab__preflight-detail">{{ 'emr.s.noFormularyDecisionIsRecordedForThisMedicati' | translate }}</p>
                  }

                  @if (!check.resolvesToPharmacyConcept && medicationItem()) {
                    <p class="medications-tab__preflight-finding">
                      <his-emr-status-badge value="Warning" kind="severity" />
                      {{ 'emr.s.pharmacyNoConceptLinked' | translate }}
                    </p>
                  }

                  @if (check.shortage; as shortage) {
                    <p class="medications-tab__preflight-finding">
                      <his-emr-status-badge [value]="shortage.severity" kind="severity" />
                      {{ (shortage.expectedResolutionDate ? 'emr.s.activeShortageExpectedBack' : 'emr.s.activeShortage') | translate: { date: shortage.expectedResolutionDate } }}.
                      {{ shortage.guidance ?? '' }}
                    </p>
                  }

                  @if (check.alternatives.length > 0) {
                    <p class="medications-tab__preflight-detail">
                      {{ 'emr.s.stockedAlternatives' | translate }}
                      @for (alternative of check.alternatives; track alternative.name; let last = $last) {
                        {{ alternative.name }} ({{ alternative.alternativeType
                        }}{{ alternative.requiresPrescriberApproval ? ', ' + ('emr.s.needsApprovalSuffix' | translate) : '' }}){{ last ? '' : ', ' }}
                      }
                    </p>
                  }
                </div>
              }

              <label class="medications-tab__field">
                {{ 'emr.s.doseValue' | translate }}
                <input pInputText type="number" min="0" step="any" formControlName="doseValue" />
              </label>
              <his-emr-clinical-lookup
                [source]="doseUnitSource"
                [label]="'emr.s.doseUnit' | translate"
                [item]="doseUnitItem()"
                (itemChange)="onDoseUnitPicked($event)"
              />
              @if (!doseUnitItem()) {
                <gl-input [label]="'emr.s.doseOtherFreeText' | translate" formControlName="dose" />
              }

              <label class="medications-tab__field" for="medications-tab-route">
                {{ 'emr.s.route' | translate }}
                <p-select inputId="medications-tab-route" formControlName="route" [options]="routeOptions">
                  <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                  <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
                </p-select>
              </label>

              <his-emr-clinical-lookup
                [source]="frequencySource"
                [label]="'emr.s.frequency' | translate"
                [required]="true"
                [item]="frequencyItem()"
                (itemChange)="frequencyItem.set($event)"
              />
              @if (!frequencyItem()) {
                <gl-input [label]="'emr.s.frequencyOtherFreeText' | translate" formControlName="frequency" />
              }

              <label class="medications-tab__field">
                {{ 'emr.s.durationDays' | translate }}
                <input pInputText type="number" min="1" step="1" formControlName="durationDays" />
              </label>

              <label class="medications-tab__field">
                {{ 'emr.s.startDate' | translate }}
                <input pInputText type="date" formControlName="startDate" />
              </label>

              <label class="medications-tab__field" for="medications-tab-source">
                {{ 'emr.s.setting' | translate }}
                <p-select inputId="medications-tab-source" formControlName="source" [options]="sourceOptions">
                  <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                  <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
                </p-select>
              </label>

              <his-emr-clinical-lookup
                [source]="diagnosisSource"
                [label]="'emr.s.indicationDiagnosis' | translate"
                [item]="indicationItem()"
                (itemChange)="indicationItem.set($event)"
              />
              @if (!indicationItem()) {
                <gl-input [label]="'emr.s.indicationOtherFreeText' | translate" formControlName="indication" />
              }
              <gl-input [label]="'emr.s.instructions' | translate" formControlName="instructions" />

              <gl-button [loading]="prescribing()" [disabled]="!canPrescribe()" (pressed)="prescribe()">{{ 'emr.s.prescribe' | translate }}</gl-button>
            </form>
          }
        }

        @if (activeMedications().length === 0) {
          <his-emr-empty
            [message]="'emr.s.noActiveMedications' | translate"
            [hint]="'emr.s.medicationsEmptyHint' | translate"
            [actionLabel]="canPrescribeMedication() && !formOpen() ? ('emr.s.prescribe' | translate) : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          <p-table [value]="activeMedications()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.medication' | translate }}</th>
                <th>{{ 'emr.s.strength' | translate }}</th>
                <th>{{ 'emr.s.dose' | translate }}</th>
                <th>{{ 'emr.s.route' | translate }}</th>
                <th>{{ 'emr.s.frequency' | translate }}</th>
                <th>{{ 'emr.s.setting' | translate }}</th>
                <th>{{ 'emr.s.start' | translate }}</th>
                <th>{{ 'emr.s.end' | translate }}</th>
                <th>{{ 'emr.s.prescriber' | translate }}</th>
                <th>{{ 'emr.s.pharmacy' | translate }}</th>
                <th class="medications-tab__actions-col">{{ 'emr.s.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-medication>
              <tr>
                <td class="medications-tab__name">{{ medication.medicationName }}</td>
                <td>{{ medication.strength || '—' }}</td>
                <td>{{ medication.dose }}</td>
                <td>{{ medication.route | emrEnum }}</td>
                <td>{{ medication.frequency }}</td>
                <td>{{ medication.source | emrEnum }}</td>
                <td>{{ medication.startDate | slice: 0 : 10 }}</td>
                <td>{{ medication.endDate ? (medication.endDate | slice: 0 : 10) : '—' }}</td>
                <td>{{ medication.prescriberName || '—' }}</td>
                <td>
                  @if (pharmacyStatusFor(medication.id); as pharmacy) {
                    <his-emr-status-badge [value]="pharmacy.status" />
                    @if (pharmacy.openClarificationCount > 0) {
                      <div class="medications-tab__pharmacy-note">
                        {{ 'emr.s.pharmacyAskedAQuestion' | translate }}
                      </div>
                    } @else if (!pharmacy.isVerifiedForCurrentVersion) {
                      <div class="medications-tab__pharmacy-note">
                        {{ 'emr.s.awaitingPharmacistCheck' | translate }}
                      </div>
                    }
                    @if (pharmacy.requestedQuantity !== null) {
                      <div class="medications-tab__pharmacy-note">
                        {{ pharmacy.dispensedQuantity }} / {{ pharmacy.requestedQuantity }}
                      </div>
                    }
                  } @else {
                    <span class="medications-tab__pharmacy-note">{{ 'emr.s.notSentToPharmacy' | translate }}</span>
                  }
                </td>
                <td class="medications-tab__actions-col">
                  @if (canPrescribeMedication()) {
                    <gl-button variant="secondary" (pressed)="hold(medication)">{{ 'emr.s.hold' | translate }}</gl-button>
                    <gl-button variant="secondary" (pressed)="openAdvanceForm(medication)">{{ 'emr.s.changeStatus' | translate }}</gl-button>
                    <gl-button variant="danger" (pressed)="openDiscontinueForm(medication)">{{ 'emr.s.discontinue' | translate }}</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        }
      </his-emr-section>

      @if (heldMedications().length > 0) {
        <his-emr-section [heading]="'emr.s.onHold' | translate" [count]="heldMedications().length">
          <p-table [value]="heldMedications()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.medication' | translate }}</th>
                <th>{{ 'emr.s.dose' | translate }}</th>
                <th>{{ 'emr.s.route' | translate }}</th>
                <th>{{ 'emr.s.frequency' | translate }}</th>
                <th>{{ 'emr.s.status' | translate }}</th>
                <th class="medications-tab__actions-col">{{ 'emr.s.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-medication>
              <tr class="gl-row--warning">
                <td class="medications-tab__name">{{ medication.medicationName }}</td>
                <td>{{ medication.dose }}</td>
                <td>{{ medication.route | emrEnum }}</td>
                <td>{{ medication.frequency }}</td>
                <td><his-emr-status-badge [value]="medication.status" /></td>
                <td class="medications-tab__actions-col">
                  @if (canPrescribeMedication()) {
                    <gl-button variant="secondary" (pressed)="resume(medication)">{{ 'emr.s.resume' | translate }}</gl-button>
                    <gl-button variant="danger" (pressed)="openDiscontinueForm(medication)">{{ 'emr.s.discontinue' | translate }}</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        </his-emr-section>
      }

      <his-emr-section [heading]="'emr.s.medicationHistory' | translate" [count]="historicalMedications().length">
        <gl-button section-actions variant="secondary" (pressed)="showHistory.set(!showHistory())">
          {{ showHistory() ? ('emr.s.hide' | translate) : ('emr.s.show' | translate) }}
        </gl-button>
        @if (showHistory()) {
          @if (loading() && medications().length === 0) {
            <p class="medications-tab__meta">{{ 'emr.s.loadingMedicationHistory' | translate }}</p>
          } @else if (historicalMedications().length === 0) {
            <his-emr-empty [message]="'emr.s.noCompletedCancelledOrDiscontinuedMedication' | translate" />
          } @else {
            <p-table [value]="historicalMedications()" styleClass="gl-dense">
              <ng-template #header>
                <tr>
                  <th>{{ 'emr.s.medication' | translate }}</th>
                  <th>{{ 'emr.s.dose' | translate }}</th>
                  <th>{{ 'emr.s.route' | translate }}</th>
                  <th>{{ 'emr.s.frequency' | translate }}</th>
                  <th>{{ 'emr.s.start' | translate }}</th>
                  <th>{{ 'emr.s.end' | translate }}</th>
                  <th>{{ 'emr.s.status' | translate }}</th>
                  <th>{{ 'emr.s.reason' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-medication>
                <tr class="gl-row--inactive">
                  <td>{{ medication.medicationName }}</td>
                  <td>{{ medication.dose }}</td>
                  <td>{{ medication.route | emrEnum }}</td>
                  <td>{{ medication.frequency }}</td>
                  <td>{{ medication.startDate | slice: 0 : 10 }}</td>
                  <td>{{ medication.endDate ? (medication.endDate | slice: 0 : 10) : '—' }}</td>
                  <td><his-emr-status-badge [value]="medication.status" /></td>
                  <td>{{ medication.discontinuationReason || '—' }}</td>
                </tr>
              </ng-template>
            </p-table>
            @if (hasMore()) {
              <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">{{ 'emr.s.loadOlderMedications' | translate }}</gl-button>
            }
          }
        }
      </his-emr-section>

      @if (advancingOrder(); as medication) {
        <his-emr-section [heading]="'emr.s.changeStatusHeading' | translate: { medication: medication.medicationName }">
          <form class="medications-tab__inline-form" [formGroup]="advanceForm" (ngSubmit)="submitAdvance(medication.id)">
            <label class="medications-tab__field" for="medications-tab-target-status">
              {{ 'emr.s.targetStatus' | translate }}
              <p-select inputId="medications-tab-target-status" formControlName="targetStatus" [options]="forwardStatusOptions">
                <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
              </p-select>
            </label>
            <gl-button [loading]="transitioning()" (pressed)="submitAdvance(medication.id)">{{ 'emr.s.submit' | translate }}</gl-button>
            <gl-button variant="secondary" (pressed)="advancingOrder.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
          </form>
        </his-emr-section>
      }

      @if (discontinuingOrder(); as medication) {
        <his-emr-section [heading]="'emr.s.discontinueOrderHeading' | translate: { order: medication.medicationName }">
          <form class="medications-tab__inline-form" [formGroup]="discontinueForm" (ngSubmit)="submitDiscontinue(medication.id)">
            <his-emr-clinical-lookup
              [source]="discontinueReasonSource"
              [label]="'emr.s.reason' | translate"
              [required]="true"
              [item]="discontinueReasonItem()"
              (itemChange)="discontinueReasonItem.set($event)"
            />
            @if (!discontinueReasonItem()) {
              <gl-input [label]="'emr.s.reasonOtherFreeText' | translate" formControlName="reason" />
            }
            <gl-button
              variant="danger"
              [loading]="transitioning()"
              [disabled]="!canDiscontinue()"
              (pressed)="submitDiscontinue(medication.id)"
            >{{ 'emr.s.discontinue' | translate }}</gl-button>
            <gl-button variant="secondary" (pressed)="discontinuingOrder.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
          </form>
        </his-emr-section>
      }
    </div>
  `,
})
export class MedicationsTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly medicationService = inject(MedicationOrderService);
  private readonly encounterService = inject(EncounterService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly permissionService = inject(PermissionService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly medications = signal<MedicationOrder[]>([]);
  protected readonly activeMedications = signal<MedicationOrder[]>([]);
  protected readonly encounters = signal<Encounter[]>([]);
  protected readonly loading = signal(false);
  protected readonly prescribing = signal(false);
  protected readonly transitioning = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly showHistory = signal(false);

  protected readonly advancingOrder = signal<MedicationOrder | null>(null);
  protected readonly discontinuingOrder = signal<MedicationOrder | null>(null);

  protected readonly canPrescribeMedication = computed(() => this.permissionService.hasPermission('emr:medications:write'));

  protected readonly heldMedications = computed(() =>
    this.medications().filter((medication) => medication.status === 'OnHold'),
  );

  protected readonly historicalMedications = computed(() =>
    this.medications().filter((medication) => HISTORICAL_STATUSES.has(medication.status)),
  );

  /** Warns while prescribing, not after filing, when the drug is already on the active list. */
  protected readonly duplicateWarning = computed(() => {
    this.translate.currentLang();
    const name = (this.medicationItem()?.nameEn ?? this.form.getRawValue().medicationName).trim().toLowerCase();

    if (name.length === 0) {
      return null;
    }

    const existing = this.activeMedications().find(
      (medication) =>
        medication.medicationName.toLowerCase() === name || (medication.genericName ?? '').toLowerCase() === name,
    );

    return existing
      ? this.translate.instant('emr.s.duplicateMedicationWarning', {
          medication: existing.medicationName,
          dose: existing.dose,
          frequency: existing.frequency,
        })
      : null;
  });

  protected readonly routeOptions = MEDICATION_ROUTE_OPTIONS;

  protected readonly medicationSource: ClinicalLookupSource = { kind: 'medications' };
  protected readonly doseUnitSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'dose-unit' };
  protected readonly frequencySource: ClinicalLookupSource = { kind: 'catalog', catalog: 'frequency' };
  protected readonly diagnosisSource: ClinicalLookupSource = { kind: 'diagnoses' };
  protected readonly discontinueReasonSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'reason-discontinuation' };
  protected readonly medicationItem = signal<ClinicalLookupItem | null>(null);
  protected readonly doseUnitItem = signal<ClinicalLookupItem | null>(null);
  protected readonly frequencyItem = signal<ClinicalLookupItem | null>(null);
  protected readonly indicationItem = signal<ClinicalLookupItem | null>(null);
  protected readonly discontinueReasonItem = signal<ClinicalLookupItem | null>(null);
  protected readonly sourceOptions = MEDICATION_SOURCE_OPTIONS;
  protected readonly forwardStatusOptions = MEDICATION_FORWARD_STATUS_OPTIONS;

  protected readonly encounterOptions = computed(() => {
    this.translate.currentLang();
    return this.encounters().map((encounter) => ({
      label:
        encounter.status === 'InProgress'
          ? this.translate.instant('emr.s.encounterOptionOpen', { date: localDay(encounter.startedAt), reason: encounter.reason })
          : `${localDay(encounter.startedAt)} — ${encounter.reason}`,
      value: encounter.id,
    }));
  });

  private nextCursor: string | null = null;

  /** The pre-signing verdicts for what is currently typed; null until a medication is named. */
  protected readonly preflight = signal<PrescribingPreflight | null>(null);
  private preflightTimer: ReturnType<typeof setTimeout> | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    encounterId: [null as string | null, Validators.required],
    medicationName: [''],
    genericName: [''],
    strength: [''],
    dose: [''],
    doseValue: [null as number | null],
    route: ['Oral' as MedicationRoute, Validators.required],
    frequency: [''],
    durationDays: [null as number | null],
    startDate: [localDateKey(), Validators.required],
    source: ['Outpatient' as MedicationSource, Validators.required],
    indication: [''],
    instructions: [''],
  });

  protected readonly advanceForm = this.formBuilder.nonNullable.group({
    targetStatus: ['OnHold' as MedicationOrderStatus, Validators.required],
  });

  protected readonly discontinueForm = this.formBuilder.nonNullable.group({
    reason: [''],
  });

  protected canDiscontinue(): boolean {
    return this.discontinueReasonItem() !== null || this.discontinueForm.getRawValue().reason.trim().length > 0;
  }

  protected formularyNotice(status: string): string {
    switch (status) {
      case 'Restricted':
        return this.translate.instant('emr.s.formularyNoticeRestricted');
      case 'NonFormulary':
        return this.translate.instant('emr.s.formularyNoticeNonFormulary');
      case 'TemporarilyUnavailable':
        return this.translate.instant('emr.s.formularyNoticeTemporarilyUnavailable');
      case 'Retired':
        return this.translate.instant('emr.s.formularyNoticeRetired');
      default:
        return '';
    }
  }

  protected onMedicationPicked(item: ClinicalLookupItem | null): void {
    this.medicationItem.set(item);
    this.schedulePreflight();
  }

  protected onDoseUnitPicked(item: ClinicalLookupItem | null): void {
    this.doseUnitItem.set(item);
    this.schedulePreflight();
  }

  private schedulePreflight(): void {
    if (this.preflightTimer !== null) {
      clearTimeout(this.preflightTimer);
    }

    this.preflightTimer = setTimeout(() => this.runPreflight(), 400);
  }

  private runPreflight(): void {
    const value = this.form.getRawValue();
    const name = this.medicationItem()?.nameEn ?? value.medicationName.trim();

    if (!name) {
      this.preflight.set(null);
      return;
    }

    this.medicationService
      .preflight({
        patientId: this.patientId,
        medicationDefinitionId: this.medicationItem()?.id ?? null,
        medicationName: name,
        doseValue: value.doseValue,
        doseUnitItemId: this.doseUnitItem()?.id ?? null,
        route: value.route,
      })
      .subscribe({
        next: (result) => this.preflight.set(result),
        // A failed preflight never blocks prescribing -- it just goes silent.
        error: () => this.preflight.set(null),
      });
  }

  protected readonly pharmacyStatuses = signal<Map<string, MedicationOrderPharmacyStatus>>(new Map());

  ngOnInit(): void {
    this.load(true);
    this.loadActive();
    this.loadPharmacyStatus();

    // Re-run the preflight as the prescription takes shape: medication pick, dose, unit, route.
    // Debounced so a typed dose does not fire a request per keystroke.
    this.form.controls.doseValue.valueChanges.subscribe(() => this.schedulePreflight());
    this.form.controls.route.valueChanges.subscribe(() => this.schedulePreflight());
    this.form.controls.medicationName.valueChanges.subscribe(() => this.schedulePreflight());

    this.encounterService.listForPatient(this.patientId, null, 50).subscribe((page) => {
      const encounters = [...page.items];
      this.encounters.set(encounters);

      const openEncounter = encounters.find((encounter) => encounter.status === 'InProgress');

      if (openEncounter && !this.form.getRawValue().encounterId) {
        this.form.patchValue({ encounterId: openEncounter.id });
      }
    });
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected canPrescribe(): boolean {
    const value = this.form.getRawValue();
    const hasMedication = this.medicationItem() !== null || value.medicationName.trim().length > 0;
    const hasDose = (value.doseValue !== null && this.doseUnitItem() !== null) || value.dose.trim().length > 0;
    const hasFrequency = this.frequencyItem() !== null || value.frequency.trim().length > 0;
    return this.form.valid && hasMedication && hasDose && hasFrequency;
  }

  protected prescribe(): void {
    if (!this.canPrescribe()) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.encounterId) {
      return;
    }

    this.prescribing.set(true);

    const doseUnit = this.doseUnitItem();
    const dose = value.doseValue !== null && doseUnit ? value.doseValue + ' ' + doseUnit.nameEn : value.dose;
    const frequency = this.frequencyItem()?.nameEn ?? value.frequency;

    this.medicationService
      .prescribe({
        patientId: this.patientId,
        encounterId: value.encounterId,
        medicationName: this.medicationItem() ? null : value.medicationName,
        dose,
        route: value.route,
        frequency,
        startDate: value.startDate,
        source: value.source,
        genericName: value.genericName || null,
        brand: null,
        strength: value.strength || null,
        duration: value.durationDays !== null ? value.durationDays + ' days' : null,
        timing: null,
        endDate: null,
        indication: this.indicationItem()?.nameEn ?? (value.indication || null),
        instructions: value.instructions || null,
        medicationDefinitionId: this.medicationItem()?.id ?? null,
        doseValue: value.doseValue,
        doseUnitItemId: doseUnit?.id ?? null,
        frequencyItemId: this.frequencyItem()?.id ?? null,
        durationDays: value.durationDays,
        indicationDiagnosisId: this.indicationItem()?.id ?? null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('emr.s.medicationPrescribed'));
          this.medicationItem.set(null);
          this.doseUnitItem.set(null);
          this.frequencyItem.set(null);
          this.indicationItem.set(null);
          this.form.reset({
            encounterId: value.encounterId,
            medicationName: '',
            genericName: '',
            strength: '',
            dose: '',
            doseValue: null,
            route: 'Oral',
            frequency: '',
            durationDays: null,
            startDate: localDateKey(),
            source: value.source,
            indication: '',
            instructions: '',
          });
          this.prescribing.set(false);
          this.formOpen.set(false);
          this.load(true);
          this.loadActive();
        },
        error: () => {
          this.toastService.error(this.translate.instant('emr.s.failedToPrescribe'));
          this.prescribing.set(false);
        },
      });
  }

  protected hold(medication: MedicationOrder): void {
    this.transition(medication.id, 'OnHold', this.translate.instant('emr.s.medicationHeld'));
  }

  protected resume(medication: MedicationOrder): void {
    this.transition(medication.id, 'Active', this.translate.instant('emr.s.medicationResumed'));
  }

  protected openAdvanceForm(medication: MedicationOrder): void {
    this.advanceForm.reset({ targetStatus: medication.status === 'Active' ? 'OnHold' : 'Active' });
    this.advancingOrder.set(medication);
    this.discontinuingOrder.set(null);
  }

  protected submitAdvance(id: string): void {
    if (this.advanceForm.invalid) {
      return;
    }

    this.transition(id, this.advanceForm.getRawValue().targetStatus, this.translate.instant('emr.s.medicationStatusUpdated'));
  }

  protected openDiscontinueForm(medication: MedicationOrder): void {
    this.discontinueForm.reset({ reason: '' });
    this.discontinueReasonItem.set(null);
    this.discontinuingOrder.set(medication);
    this.advancingOrder.set(null);
  }

  protected submitDiscontinue(id: string): void {
    if (!this.canDiscontinue()) {
      return;
    }

    this.transitioning.set(true);

    const reasonItem = this.discontinueReasonItem();
    const reason = reasonItem?.nameEn ?? this.discontinueForm.getRawValue().reason;

    this.medicationService.discontinue(id, reason, reasonItem?.id ?? null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.medicationDiscontinued'));
        this.transitioning.set(false);
        this.discontinuingOrder.set(null);
        this.refresh();
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToDiscontinueMedication'));
        this.transitioning.set(false);
      },
    });
  }

  private transition(id: string, targetStatus: MedicationOrderStatus, successMessage: string): void {
    this.transitioning.set(true);

    this.medicationService.advanceStatus(id, targetStatus).subscribe({
      next: () => {
        this.toastService.success(successMessage);
        this.transitioning.set(false);
        this.advancingOrder.set(null);
        this.refresh();
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToUpdateMedicationStatus'));
        this.transitioning.set(false);
      },
    });
  }

  private refresh(): void {
    this.load(true);
    this.loadActive();
  }

  /**
   * The return leg of prescribing. Failing quietly is deliberate: pharmacy status is context, and a
   * pharmacy outage must not stop a prescriber reading the medication list.
   */
  private loadPharmacyStatus(): void {
    this.medicationService.pharmacyStatus(this.patientId).subscribe({
      next: (rows) => this.pharmacyStatuses.set(new Map(rows.map((row) => [row.medicationOrderId, row]))),
      error: () => this.pharmacyStatuses.set(new Map()),
    });
  }

  protected pharmacyStatusFor(medicationOrderId: string): MedicationOrderPharmacyStatus | null {
    return this.pharmacyStatuses().get(medicationOrderId) ?? null;
  }

  private loadActive(): void {
    this.medicationService.listForPatient(this.patientId, null, 50, 'Active').subscribe((page) => {
      this.activeMedications.set([...page.items]);
    });
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.medications.set([]);
    }

    this.loading.set(true);

    this.medicationService.listForPatient(this.patientId, this.nextCursor).subscribe({
      next: (page) => {
        this.medications.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToLoadMedications'));
        this.loading.set(false);
      },
    });
  }
}

const HISTORICAL_STATUSES = new Set<MedicationOrderStatus>(['Completed', 'Discontinued', 'Cancelled']);
