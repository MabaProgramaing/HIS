import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { InputNumberModule } from 'primeng/inputnumber';
import { TextareaModule } from 'primeng/textarea';
import { Observable } from 'rxjs';
import { ButtonComponent, ConfirmDialogService, InputComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { ClinicalLookupComponent } from '../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../clinical-reference/clinical-reference.service';
import { SectionCardComponent } from '../shared/section-card.component';
import { StatusBadgeComponent } from '../shared/status-badge.component';
import { EmptyStateComponent } from '../shared/empty-state.component';
import { SurgeryService } from './surgery.service';
import {
  ANAESTHESIA_EVENT_TYPE_OPTIONS,
  ANAESTHESIA_TYPE_OPTIONS,
  AnaesthesiaEventType,
  AnaesthesiaRecord,
  AnaesthesiaType,
} from './surgery.models';
import { EmrEnumPipe } from '../shared/enum-label';

/**
 * The anaesthetic record (spec §30). It is written in three stages -- the pre-operative assessment,
 * the intra-operative chart, and the recovery handover -- and the chart in the middle is a timeline,
 * not a form: induction, airway, drugs, fluids, observations and incidents are each stamped with the
 * time they happened, because that sequence is the record.
 */
@Component({
  selector: 'his-emr-anaesthesia-record',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrEnumPipe, TranslatePipe, 
    ReactiveFormsModule,
    DatePipe,
    ButtonComponent,
    InputComponent,
    SelectModule,
    InputNumberModule,
    TextareaModule,
    ClinicalLookupComponent,
    SectionCardComponent,
    StatusBadgeComponent,
    EmptyStateComponent,
  ],
  template: `
    <his-emr-section [heading]="'emr.s.anaesthesia' | translate" [subtitle]="record() ? null : ('emr.s.noAnaestheticRecordForThisCase' | translate)">
      @if (record(); as anaesthesia) {
        <div section-actions class="anaesthesia__actions">
          <his-emr-status-badge [value]="anaesthesia.status" />
          <span class="anaesthesia__type">{{ anaesthesia.anaesthesiaType | emrEnum }}</span>
        </div>
      }

      @if (loading()) {
        <p class="anaesthesia__meta">{{ 'emr.s.loadingAnaestheticRecord' | translate }}</p>
      } @else if (!record()) {
        <his-emr-empty
          [message]="'emr.s.noAnaestheticRecordHasBeenStarted' | translate"
          [hint]="'emr.s.thePreOperativeAnaestheticAssessmentIsWhatMa' | translate"
          [actionLabel]="canWrite() ? ('emr.s.startAssessment' | translate) : null"
          (action)="assessmentOpen.set(true)"
        />
      }

      @if (assessmentOpen() || (record() && record()!.status === 'Assessment')) {
        <form [formGroup]="assessmentForm" (ngSubmit)="saveAssessment()">
          <label class="anaesthesia__field" for="anaesthesia-type">
            {{ 'emr.s.anaesthesiaType' | translate }}
            <p-select inputId="anaesthesia-type" formControlName="anaesthesiaType" [options]="anaesthesiaTypeOptions">
              <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
              <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
            </p-select>
          </label>

          <his-emr-clinical-lookup
            [source]="asaSource"
            [label]="'emr.s.asaPhysicalStatus' | translate"
            [item]="asaItem()"
            (itemChange)="asaItem.set($event)"
          />

          <his-emr-clinical-lookup
            [source]="airwaySource"
            [label]="'emr.s.airwayAssessment' | translate"
            [item]="airwayItem()"
            (itemChange)="airwayItem.set($event)"
          />

          <gl-input [label]="'emr.s.fastingStatus' | translate" formControlName="fastingStatus" />
          <gl-input [label]="'emr.s.relevantHistory' | translate" formControlName="relevantHistory" />
          <gl-input [label]="'emr.s.anaestheticPlan' | translate" formControlName="anaesthesiaPlan" />
          <gl-input [label]="'emr.s.identifiedRisks' | translate" formControlName="identifiedRisks" />

          <div class="anaesthesia__form-actions">
            <gl-button [loading]="acting()" (pressed)="saveAssessment()">
              {{ record() ? ('emr.s.saveAssessment' | translate) : ('emr.s.startAssessment' | translate) }}
            </gl-button>
            @if (record()) {
              <gl-button variant="secondary" [loading]="acting()" (pressed)="begin()">{{ 'emr.s.beginAnaesthesia' | translate }}</gl-button>
            } @else {
              <gl-button variant="secondary" (pressed)="assessmentOpen.set(false)">{{ 'emr.s.cancel' | translate }}</gl-button>
            }
          </div>
        </form>
      }

      @if (record(); as anaesthesia) {
        @if (anaesthesia.status !== 'Assessment') {
          <dl class="anaesthesia__summary">
            <div><dt>{{ 'emr.s.anaesthetist' | translate }}</dt><dd>{{ anaesthesia.anaesthetistName ?? '—' }}</dd></div>
            <div><dt>{{ 'emr.s.asaShort' | translate }}</dt><dd>{{ anaesthesia.asaClassification ?? '—' }}</dd></div>
            <div><dt>{{ 'emr.s.airway' | translate }}</dt><dd>{{ anaesthesia.airwayAssessment ?? '—' }}</dd></div>
            <div><dt>{{ 'emr.s.started' | translate }}</dt><dd>{{ anaesthesia.startedAt ? (anaesthesia.startedAt | date: 'short') : '—' }}</dd></div>
            <div><dt>{{ 'emr.s.ended' | translate }}</dt><dd>{{ anaesthesia.endedAt ? (anaesthesia.endedAt | date: 'short') : '—' }}</dd></div>
            <div><dt>{{ 'emr.s.monitoring' | translate }}</dt><dd>{{ anaesthesia.monitoringUsed ?? '—' }}</dd></div>
            @if (anaesthesia.aldreteScore !== null) {
              <div><dt>{{ 'emr.s.aldrete' | translate }}</dt><dd>{{ anaesthesia.aldreteScore }} / 10</dd></div>
            }
          </dl>

          <h4 class="anaesthesia__heading">{{ 'emr.s.intraOperativeChart' | translate }}</h4>

          @if (anaesthesia.events.length === 0) {
            <his-emr-empty [message]="'emr.s.nothingLoggedYet' | translate" [hint]="'emr.s.inductionAirwayDrugsFluidsAndObservationsAre' | translate" />
          } @else {
            <ol class="anaesthesia__timeline">
              @for (event of anaesthesia.events; track event.id) {
                <li class="anaesthesia__event" [class.anaesthesia__event--incident]="event.eventType === 'Incident'">
                  <span class="anaesthesia__event-time">{{ event.occurredAt | date: 'HH:mm' }}</span>
                  <span class="anaesthesia__event-type">{{ event.eventType | emrEnum }}</span>
                  <span class="anaesthesia__event-body">
                    {{ event.description }}
                    @if (event.dose) {
                      <span class="anaesthesia__event-detail">{{ event.dose }}{{ event.route ? ' ' + event.route : '' }}</span>
                    }
                    @if (observationOf(event); as observation) {
                      <span class="anaesthesia__event-detail">{{ observation }}</span>
                    }
                  </span>
                </li>
              }
            </ol>
          }

          @if (canWrite() && anaesthesia.status === 'InProgress') {
            <form [formGroup]="eventForm" (ngSubmit)="logEvent()">
              <label class="anaesthesia__field" for="anaesthesia-event-type">
                {{ 'emr.s.event' | translate }}
                <p-select inputId="anaesthesia-event-type" formControlName="eventType" [options]="eventTypeOptions">
                  <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                  <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
                </p-select>
              </label>

              <gl-input [label]="'emr.s.description' | translate" formControlName="description" />
              <!-- A drug is coded: the medication, a dose value in a catalog unit, and a catalog route
                   (structured-data policy §12/§16). Free text only when the catalog has no fit. -->
              @if (eventForm.controls.eventType.value === 'MedicationGiven') {
                <his-emr-clinical-lookup [source]="medicationSource" [label]="'emr.s.medication' | translate"
                  [item]="medicationItem()" (itemChange)="onMedicationPicked($event)" />
              }
              <label class="anaesthesia__field" for="anaesthesia-dose-value">
                {{ 'emr.s.doseValue' | translate }}
                <p-inputnumber inputId="anaesthesia-dose-value" formControlName="doseValue" [min]="0"
                  [minFractionDigits]="0" [maxFractionDigits]="4" />
              </label>
              <his-emr-clinical-lookup [source]="doseUnitSource" [label]="'emr.s.doseUnit' | translate"
                [item]="doseUnitItem()" (itemChange)="doseUnitItem.set($event)" />
              @if (!doseUnitItem()) {
                <gl-input [label]="'emr.s.doseOtherFreeText' | translate" formControlName="dose" />
              }
              <his-emr-clinical-lookup [source]="routeSource" [label]="'emr.s.route' | translate"
                [item]="routeItem()" (itemChange)="routeItem.set($event)" />
              @if (!routeItem()) {
                <gl-input [label]="'emr.s.routeOtherNotInCatalog' | translate" formControlName="route" />
              }

              <label class="anaesthesia__field" for="anaesthesia-hr">
                {{ 'emr.s.heartRate' | translate }}
                <p-inputnumber inputId="anaesthesia-hr" formControlName="heartRate" [min]="0" [max]="300" />
              </label>
              <label class="anaesthesia__field" for="anaesthesia-sbp">
                {{ 'emr.s.systolicBp' | translate }}
                <p-inputnumber inputId="anaesthesia-sbp" formControlName="systolicBloodPressure" [min]="0" [max]="300" />
              </label>
              <label class="anaesthesia__field" for="anaesthesia-dbp">
                {{ 'emr.s.diastolicBp' | translate }}
                <p-inputnumber inputId="anaesthesia-dbp" formControlName="diastolicBloodPressure" [min]="0" [max]="200" />
              </label>
              <label class="anaesthesia__field" for="anaesthesia-spo2">
                {{ 'emr.s.spo2PercentShort' | translate }}
                <p-inputnumber inputId="anaesthesia-spo2" formControlName="oxygenSaturation" [min]="0" [max]="100" />
              </label>

              <div class="anaesthesia__form-actions">
                <gl-button [loading]="acting()" [disabled]="eventForm.invalid || !doseComplete()" (pressed)="logEvent()">{{ 'emr.s.logEvent' | translate }}</gl-button>
              </div>
            </form>

            <form [formGroup]="completeForm" (ngSubmit)="complete()">
              <h4 class="anaesthesia__heading">{{ 'emr.s.handoverToRecovery' | translate }}</h4>
              <label class="anaesthesia__field" for="anaesthesia-aldrete">
                {{ 'emr.s.aldreteScore010' | translate }}
                <p-inputnumber inputId="anaesthesia-aldrete" formControlName="aldreteScore" [min]="0" [max]="10" />
              </label>
              <label class="anaesthesia__field anaesthesia__field--wide" for="anaesthesia-recovery">
                {{ 'emr.s.recoveryNotes' | translate }}
                <textarea id="anaesthesia-recovery" pTextarea formControlName="recoveryNotes" rows="3"></textarea>
              </label>
              <label class="anaesthesia__field anaesthesia__field--wide" for="anaesthesia-instructions">
                {{ 'emr.s.postAnaestheticInstructions' | translate }}
                <textarea id="anaesthesia-instructions" pTextarea formControlName="postAnaestheticInstructions" rows="3"></textarea>
              </label>
              <div class="anaesthesia__form-actions">
                <gl-button [loading]="acting()" (pressed)="complete()">{{ 'emr.s.completeAnaesthesia' | translate }}</gl-button>
              </div>
            </form>
          }

          @if (anaesthesia.status === 'Completed') {
            <h4 class="anaesthesia__heading">{{ 'emr.s.recovery' | translate }}</h4>
            <p class="anaesthesia__text">{{ anaesthesia.recoveryNotes || ('emr.s.noRecoveryNotesRecorded' | translate) }}</p>
            <p class="anaesthesia__text">{{ anaesthesia.postAnaestheticInstructions || ('emr.s.noPostAnaestheticInstructionsRecorded' | translate) }}</p>
          }
        }
      }
    </his-emr-section>
  `,
})
export class AnaesthesiaRecordComponent {
  readonly surgeryCaseId = input.required<string>();

  private readonly surgeryService = inject(SurgeryService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly permissionService = inject(PermissionService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly record = signal<AnaesthesiaRecord | null>(null);
  protected readonly loading = signal(false);
  protected readonly acting = signal(false);
  protected readonly assessmentOpen = signal(false);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:anaesthesia:write'));

  protected readonly anaesthesiaTypeOptions = ANAESTHESIA_TYPE_OPTIONS;
  protected readonly eventTypeOptions = ANAESTHESIA_EVENT_TYPE_OPTIONS;

  protected readonly asaSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'asa-classification' };
  protected readonly airwaySource: ClinicalLookupSource = { kind: 'catalog', catalog: 'airway-assessment' };
  protected readonly asaItem = signal<ClinicalLookupItem | null>(null);
  protected readonly airwayItem = signal<ClinicalLookupItem | null>(null);
  protected readonly medicationSource: ClinicalLookupSource = { kind: 'medications' };
  protected readonly doseUnitSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'dose-unit' };
  protected readonly routeSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'route' };
  protected readonly medicationItem = signal<ClinicalLookupItem | null>(null);
  protected readonly doseUnitItem = signal<ClinicalLookupItem | null>(null);
  protected readonly routeItem = signal<ClinicalLookupItem | null>(null);

  protected readonly assessmentForm = this.formBuilder.nonNullable.group({
    anaesthesiaType: ['General' as AnaesthesiaType, Validators.required],
    relevantHistory: [''],
    fastingStatus: [''],
    anaesthesiaPlan: [''],
    identifiedRisks: [''],
  });

  protected readonly eventForm = this.formBuilder.nonNullable.group({
    eventType: ['Observation' as AnaesthesiaEventType, Validators.required],
    description: ['', Validators.required],
    doseValue: [null as number | null],
    dose: [''],
    route: [''],
    heartRate: [null as number | null],
    systolicBloodPressure: [null as number | null],
    diastolicBloodPressure: [null as number | null],
    oxygenSaturation: [null as number | null],
  });

  protected readonly completeForm = this.formBuilder.nonNullable.group({
    aldreteScore: [null as number | null],
    recoveryNotes: [''],
    postAnaestheticInstructions: [''],
  });

  constructor() {
    queueMicrotask(() => this.load());
  }

  protected observationOf(event: AnaesthesiaRecord['events'][number]): string | null {
    const parts: string[] = [];

    if (event.heartRate !== null) {
      parts.push(this.translate.instant('emr.s.hrValue', { value: event.heartRate }));
    }

    if (event.systolicBloodPressure !== null && event.diastolicBloodPressure !== null) {
      parts.push(
        this.translate.instant('emr.s.bpValue', {
          systolic: event.systolicBloodPressure,
          diastolic: event.diastolicBloodPressure,
        }),
      );
    }

    if (event.oxygenSaturation !== null) {
      parts.push(`SpO₂ ${event.oxygenSaturation}%`);
    }

    return parts.length === 0 ? null : parts.join(' · ');
  }

  protected saveAssessment(): void {
    if (this.assessmentForm.invalid) {
      return;
    }

    const value = this.assessmentForm.getRawValue();
    const request = {
      anaesthesiaType: value.anaesthesiaType,
      asaClassificationItemId: this.asaItem()?.id ?? null,
      asaClassification: this.asaItem()?.nameEn ?? null,
      airwayAssessmentItemId: this.airwayItem()?.id ?? null,
      airwayAssessment: this.airwayItem()?.nameEn ?? null,
      relevantHistory: value.relevantHistory || null,
      fastingStatus: value.fastingStatus || null,
      anaesthesiaPlan: value.anaesthesiaPlan || null,
      identifiedRisks: value.identifiedRisks || null,
    };

    this.acting.set(true);
    const existing = this.record();

    const request$: Observable<unknown> = existing
      ? this.surgeryService.updateAnaesthesiaAssessment(existing.id, request)
      : this.surgeryService.startAnaesthesiaAssessment(this.surgeryCaseId(), request);

    request$.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.anaestheticAssessmentSaved'));
        this.acting.set(false);
        this.assessmentOpen.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToSaveTheAnaestheticAssessment'));
        this.acting.set(false);
      },
    });
  }

  protected begin(): void {
    const existing = this.record();

    if (!existing) {
      return;
    }

    this.acting.set(true);

    this.surgeryService.beginAnaesthesia(existing.id, null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.anaesthesiaStarted'));
        this.acting.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToStartAnaesthesia'));
        this.acting.set(false);
      },
    });
  }

  /** A coded dose needs both halves; the backend refuses a value without a unit and vice versa. */
  protected doseComplete(): boolean {
    return (this.eventForm.controls.doseValue.value === null) === (this.doseUnitItem() === null);
  }

  protected onMedicationPicked(item: ClinicalLookupItem | null): void {
    this.medicationItem.set(item);
    // The timeline reads by description; a picked drug names itself unless the user already wrote one.
    if (item && !this.eventForm.controls.description.value.trim()) {
      this.eventForm.controls.description.setValue(item.nameEn);
    }
  }

  protected logEvent(): void {
    const existing = this.record();

    if (!existing || this.eventForm.invalid || !this.doseComplete()) {
      return;
    }

    const value = this.eventForm.getRawValue();
    const isDrug = value.eventType === 'MedicationGiven';
    this.acting.set(true);

    this.surgeryService
      .logAnaesthesiaEvent(existing.id, {
        eventType: value.eventType,
        occurredAt: new Date().toISOString(),
        description: value.description,
        medicationDefinitionId: isDrug ? (this.medicationItem()?.id ?? null) : null,
        doseValue: this.doseUnitItem() ? value.doseValue : null,
        doseUnitItemId: this.doseUnitItem()?.id ?? null,
        dose: this.doseUnitItem() ? null : value.dose || null,
        routeItemId: this.routeItem()?.id ?? null,
        route: this.routeItem() ? null : value.route || null,
        heartRate: value.heartRate,
        systolicBloodPressure: value.systolicBloodPressure,
        diastolicBloodPressure: value.diastolicBloodPressure,
        oxygenSaturation: value.oxygenSaturation,
      })
      .subscribe({
        next: () => {
          this.acting.set(false);
          this.eventForm.reset({
            eventType: value.eventType,
            description: '',
            doseValue: null,
            dose: '',
            route: '',
            heartRate: null,
            systolicBloodPressure: null,
            diastolicBloodPressure: null,
            oxygenSaturation: null,
          });
          this.medicationItem.set(null);
          this.doseUnitItem.set(null);
          this.routeItem.set(null);
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('emr.s.failedToLogTheEvent'));
          this.acting.set(false);
        },
      });
  }

  protected complete(): void {
    const existing = this.record();

    if (!existing) {
      return;
    }

    const value = this.completeForm.getRawValue();

    this.confirmDialogService
      .confirm({
        title: this.translate.instant('emr.s.completeTheAnaestheticRecord'),
        message: this.translate.instant('emr.s.noFurtherIntraOperativeEvents'),
        confirmLabel: this.translate.instant('emr.s.complete'),
      })
      .then((confirmed) => {
        if (!confirmed) {
          return;
        }

        this.acting.set(true);

        this.surgeryService
          .completeAnaesthesia(
            existing.id,
            value.recoveryNotes || null,
            value.aldreteScore,
            value.postAnaestheticInstructions || null,
          )
          .subscribe({
            next: () => {
              this.toastService.success(this.translate.instant('emr.s.anaestheticRecordCompleted'));
              this.acting.set(false);
              this.load();
            },
            error: () => {
              this.toastService.error(this.translate.instant('emr.s.failedToCompleteTheAnaestheticRecord'));
              this.acting.set(false);
            },
          });
      });
  }

  private load(): void {
    this.loading.set(true);

    this.surgeryService.getAnaesthesia(this.surgeryCaseId()).subscribe({
      next: (record) => {
        this.record.set(record);
        this.loading.set(false);
        // The API answers "no record yet" with an empty 200, so null arrives here, not in error.
        if (!record) {
          return;
        }
        this.assessmentForm.patchValue({
          anaesthesiaType: record.anaesthesiaType,
          relevantHistory: record.relevantHistory ?? '',
          fastingStatus: record.fastingStatus ?? '',
          anaesthesiaPlan: record.anaesthesiaPlan ?? '',
          identifiedRisks: record.identifiedRisks ?? '',
        });
      },
      // A failed load leaves the form empty rather than taking the chart down.
      error: () => {
        this.record.set(null);
        this.loading.set(false);
      },
    });
  }
}
