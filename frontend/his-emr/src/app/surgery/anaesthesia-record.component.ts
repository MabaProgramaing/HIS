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

/**
 * The anaesthetic record (spec §30). It is written in three stages -- the pre-operative assessment,
 * the intra-operative chart, and the recovery handover -- and the chart in the middle is a timeline,
 * not a form: induction, airway, drugs, fluids, observations and incidents are each stamped with the
 * time they happened, because that sequence is the record.
 */
@Component({
  selector: 'his-emr-anaesthesia-record',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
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
    <his-emr-section heading="Anaesthesia" [subtitle]="record() ? null : 'no anaesthetic record for this case'">
      @if (record(); as anaesthesia) {
        <div section-actions class="anaesthesia__actions">
          <his-emr-status-badge [value]="anaesthesia.status" />
          <span class="anaesthesia__type">{{ anaesthesia.anaesthesiaType }}</span>
        </div>
      }

      @if (loading()) {
        <p class="anaesthesia__meta">Loading anaesthetic record…</p>
      } @else if (!record()) {
        <his-emr-empty
          message="No anaesthetic record has been started."
          hint="The pre-operative anaesthetic assessment is what makes a case safe to start."
          [actionLabel]="canWrite() ? 'Start assessment' : null"
          (action)="assessmentOpen.set(true)"
        />
      }

      @if (assessmentOpen() || (record() && record()!.status === 'Assessment')) {
        <form [formGroup]="assessmentForm" (ngSubmit)="saveAssessment()">
          <label class="anaesthesia__field" for="anaesthesia-type">
            Anaesthesia type
            <p-select inputId="anaesthesia-type" formControlName="anaesthesiaType" [options]="anaesthesiaTypeOptions" />
          </label>

          <his-emr-clinical-lookup
            [source]="asaSource"
            label="ASA physical status"
            [item]="asaItem()"
            (itemChange)="asaItem.set($event)"
          />

          <his-emr-clinical-lookup
            [source]="airwaySource"
            label="Airway assessment"
            [item]="airwayItem()"
            (itemChange)="airwayItem.set($event)"
          />

          <gl-input label="Fasting status" formControlName="fastingStatus" />
          <gl-input label="Relevant history" formControlName="relevantHistory" />
          <gl-input label="Anaesthetic plan" formControlName="anaesthesiaPlan" />
          <gl-input label="Identified risks" formControlName="identifiedRisks" />

          <div class="anaesthesia__form-actions">
            <gl-button [loading]="acting()" (pressed)="saveAssessment()">
              {{ record() ? 'Save assessment' : 'Start assessment' }}
            </gl-button>
            @if (record()) {
              <gl-button variant="secondary" [loading]="acting()" (pressed)="begin()">Begin anaesthesia</gl-button>
            } @else {
              <gl-button variant="secondary" (pressed)="assessmentOpen.set(false)">Cancel</gl-button>
            }
          </div>
        </form>
      }

      @if (record(); as anaesthesia) {
        @if (anaesthesia.status !== 'Assessment') {
          <dl class="anaesthesia__summary">
            <div><dt>Anaesthetist</dt><dd>{{ anaesthesia.anaesthetistName ?? '—' }}</dd></div>
            <div><dt>ASA</dt><dd>{{ anaesthesia.asaClassification ?? '—' }}</dd></div>
            <div><dt>Airway</dt><dd>{{ anaesthesia.airwayAssessment ?? '—' }}</dd></div>
            <div><dt>Started</dt><dd>{{ anaesthesia.startedAt ? (anaesthesia.startedAt | date: 'short') : '—' }}</dd></div>
            <div><dt>Ended</dt><dd>{{ anaesthesia.endedAt ? (anaesthesia.endedAt | date: 'short') : '—' }}</dd></div>
            <div><dt>Monitoring</dt><dd>{{ anaesthesia.monitoringUsed ?? '—' }}</dd></div>
            @if (anaesthesia.aldreteScore !== null) {
              <div><dt>Aldrete</dt><dd>{{ anaesthesia.aldreteScore }} / 10</dd></div>
            }
          </dl>

          <h4 class="anaesthesia__heading">Intra-operative chart</h4>

          @if (anaesthesia.events.length === 0) {
            <his-emr-empty message="Nothing logged yet." hint="Induction, airway, drugs, fluids and observations are logged as they happen." />
          } @else {
            <ol class="anaesthesia__timeline">
              @for (event of anaesthesia.events; track event.id) {
                <li class="anaesthesia__event" [class.anaesthesia__event--incident]="event.eventType === 'Incident'">
                  <span class="anaesthesia__event-time">{{ event.occurredAt | date: 'HH:mm' }}</span>
                  <span class="anaesthesia__event-type">{{ event.eventType }}</span>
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
                Event
                <p-select inputId="anaesthesia-event-type" formControlName="eventType" [options]="eventTypeOptions" />
              </label>

              <gl-input label="Description" formControlName="description" />
              <gl-input label="Dose" formControlName="dose" />
              <gl-input label="Route" formControlName="route" />

              <label class="anaesthesia__field" for="anaesthesia-hr">
                Heart rate
                <p-inputnumber inputId="anaesthesia-hr" formControlName="heartRate" [min]="0" [max]="300" />
              </label>
              <label class="anaesthesia__field" for="anaesthesia-sbp">
                Systolic BP
                <p-inputnumber inputId="anaesthesia-sbp" formControlName="systolicBloodPressure" [min]="0" [max]="300" />
              </label>
              <label class="anaesthesia__field" for="anaesthesia-dbp">
                Diastolic BP
                <p-inputnumber inputId="anaesthesia-dbp" formControlName="diastolicBloodPressure" [min]="0" [max]="200" />
              </label>
              <label class="anaesthesia__field" for="anaesthesia-spo2">
                SpO₂ %
                <p-inputnumber inputId="anaesthesia-spo2" formControlName="oxygenSaturation" [min]="0" [max]="100" />
              </label>

              <div class="anaesthesia__form-actions">
                <gl-button [loading]="acting()" [disabled]="eventForm.invalid" (pressed)="logEvent()">Log event</gl-button>
              </div>
            </form>

            <form [formGroup]="completeForm" (ngSubmit)="complete()">
              <h4 class="anaesthesia__heading">Handover to recovery</h4>
              <label class="anaesthesia__field" for="anaesthesia-aldrete">
                Aldrete score (0–10)
                <p-inputnumber inputId="anaesthesia-aldrete" formControlName="aldreteScore" [min]="0" [max]="10" />
              </label>
              <label class="anaesthesia__field anaesthesia__field--wide" for="anaesthesia-recovery">
                Recovery notes
                <textarea id="anaesthesia-recovery" pTextarea formControlName="recoveryNotes" rows="3"></textarea>
              </label>
              <label class="anaesthesia__field anaesthesia__field--wide" for="anaesthesia-instructions">
                Post-anaesthetic instructions
                <textarea id="anaesthesia-instructions" pTextarea formControlName="postAnaestheticInstructions" rows="3"></textarea>
              </label>
              <div class="anaesthesia__form-actions">
                <gl-button [loading]="acting()" (pressed)="complete()">Complete anaesthesia</gl-button>
              </div>
            </form>
          }

          @if (anaesthesia.status === 'Completed') {
            <h4 class="anaesthesia__heading">Recovery</h4>
            <p class="anaesthesia__text">{{ anaesthesia.recoveryNotes || 'No recovery notes recorded.' }}</p>
            <p class="anaesthesia__text">{{ anaesthesia.postAnaestheticInstructions || 'No post-anaesthetic instructions recorded.' }}</p>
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
      parts.push(`HR ${event.heartRate}`);
    }

    if (event.systolicBloodPressure !== null && event.diastolicBloodPressure !== null) {
      parts.push(`BP ${event.systolicBloodPressure}/${event.diastolicBloodPressure}`);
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
        this.toastService.success('Anaesthetic assessment saved.');
        this.acting.set(false);
        this.assessmentOpen.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to save the anaesthetic assessment. No change was saved.');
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
        this.toastService.success('Anaesthesia started.');
        this.acting.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to start anaesthesia. No change was saved.');
        this.acting.set(false);
      },
    });
  }

  protected logEvent(): void {
    const existing = this.record();

    if (!existing || this.eventForm.invalid) {
      return;
    }

    const value = this.eventForm.getRawValue();
    this.acting.set(true);

    this.surgeryService
      .logAnaesthesiaEvent(existing.id, {
        eventType: value.eventType,
        occurredAt: new Date().toISOString(),
        description: value.description,
        medicationDefinitionId: null,
        dose: value.dose || null,
        route: value.route || null,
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
            dose: '',
            route: '',
            heartRate: null,
            systolicBloodPressure: null,
            diastolicBloodPressure: null,
            oxygenSaturation: null,
          });
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to log the event. Nothing was recorded.');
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
        title: 'Complete the anaesthetic record?',
        message: 'No further intra-operative events can be logged once the record is completed.',
        confirmLabel: 'Complete',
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
              this.toastService.success('Anaesthetic record completed.');
              this.acting.set(false);
              this.load();
            },
            error: () => {
              this.toastService.error('Failed to complete the anaesthetic record. No change was saved.');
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
        this.assessmentForm.patchValue({
          anaesthesiaType: record.anaesthesiaType,
          relevantHistory: record.relevantHistory ?? '',
          fastingStatus: record.fastingStatus ?? '',
          anaesthesiaPlan: record.anaesthesiaPlan ?? '',
          identifiedRisks: record.identifiedRisks ?? '',
        });
      },
      // A case with no anaesthetic record yet is the normal starting state, not an error.
      error: () => {
        this.record.set(null);
        this.loading.set(false);
      },
    });
  }
}
