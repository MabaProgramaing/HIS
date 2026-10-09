import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { InputNumberModule } from 'primeng/inputnumber';
import {
  ButtonComponent,
  InputComponent,
  PermissionService,
  SimpleChartComponent,
  SimpleChartDatum,
  ToastService,
} from '@greenland/his-shared';
import { VitalSigns } from '../../vital-signs/vital-signs.models';
import { PatientEws, VitalSignsService } from '../../vital-signs/vital-signs.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';

type TrendMetric =
  | 'heartRate'
  | 'systolicBloodPressure'
  | 'diastolicBloodPressure'
  | 'temperatureCelsius'
  | 'respiratoryRate'
  | 'oxygenSaturation'
  | 'weightKg'
  | 'bmi'
  | 'bloodGlucose'
  | 'painScore';

interface LatestReading {
  label: string;
  value: string;
  abnormal: boolean;
}

/**
 * Screen 12 -- vital signs, in the two views the spec calls for: the latest set at a glance, and
 * the trend over time (spec §21). Recording is optimised for the nursing round -- one keyboard
 * pass down a numeric grid, encounter preselected, nothing to hunt for -- and the reading is only
 * ever entered against a real encounter.
 */
@Component({
  selector: 'his-emr-vitals-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, 
    ReactiveFormsModule,
    FormsModule,
    ButtonComponent,
    InputComponent,
    SimpleChartComponent,
    SlicePipe,
    SelectModule,
    TableModule,
    InputNumberModule,
    ClinicalLookupComponent,
    SectionCardComponent,
    EmptyStateComponent,
  ],
  template: `
    <div class="vitals-tab">
      <his-emr-section [heading]="'emr.s.latestVitalSigns2' | translate" [subtitle]="latestRecordedLabel()">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen() ? closeForm() : formOpen.set(true)">
            {{ formOpen() ? ('emr.s.cancel' | translate) : ('emr.s.recordVitalSigns2' | translate) }}
          </gl-button>
        }

        @if (formOpen()) {
          @if (correcting(); as original) {
            <div class="vitals-tab__correcting">
              <p class="vitals-tab__correcting-title">
                {{ 'emr.s.correctingReading' | translate: { time: (original.recordedAt | slice: 0 : 16) } }}
              </p>
              <p class="vitals-tab__meta">{{ 'emr.s.correctionHint' | translate }}</p>
              <his-emr-clinical-lookup
                [source]="eieReasonSource"
                [placeholder]="'emr.s.typeToSearch' | translate"
                [label]="'emr.s.correctionReason' | translate"
                [required]="true"
                [item]="correctionReason()"
                (itemChange)="correctionReason.set($event)"
              />
            </div>
          }
          @if (encounters().length === 0 && !correcting()) {
            <p class="vitals-tab__gap-notice">
              {{ 'emr.s.vitalSignsAreRecordedAgainstAnEncounterOpenA' | translate }}
            </p>
          } @else {
            <form class="vitals-tab__inline-form" [formGroup]="form" (ngSubmit)="submit()">
              @if (!correcting()) {
                <label class="vitals-tab__field" for="vitals-tab-encounter">
                  {{ 'emr.s.encounter' | translate }}
                  <p-select
                    inputId="vitals-tab-encounter"
                    formControlName="encounterId"
                    [options]="encounterOptions()"
                    optionLabel="label"
                    optionValue="value"
                    [placeholder]="'emr.s.selectEncounter' | translate"
                  />
                </label>
              }

              <label class="vitals-tab__field" for="vitals-tab-temp">
                {{ 'emr.s.temperatureCelsiusLabel' | translate }}
                <p-inputnumber
                  inputId="vitals-tab-temp"
                  formControlName="temperatureCelsius"
                  [minFractionDigits]="1"
                  [maxFractionDigits]="1"
                />
              </label>

              <label class="vitals-tab__field" for="vitals-tab-systolic">
                {{ 'emr.s.systolicBpMmhg' | translate }}
                <p-inputnumber inputId="vitals-tab-systolic" formControlName="systolicBloodPressure" />
              </label>

              <label class="vitals-tab__field" for="vitals-tab-diastolic">
                {{ 'emr.s.diastolicBpMmhg' | translate }}
                <p-inputnumber inputId="vitals-tab-diastolic" formControlName="diastolicBloodPressure" />
              </label>

              <label class="vitals-tab__field" for="vitals-tab-hr">
                {{ 'emr.s.heartRateBpm' | translate }}
                <p-inputnumber inputId="vitals-tab-hr" formControlName="heartRate" />
              </label>

              <label class="vitals-tab__field" for="vitals-tab-rr">
                {{ 'emr.s.respiratoryRateMin' | translate }}
                <p-inputnumber inputId="vitals-tab-rr" formControlName="respiratoryRate" />
              </label>

              <label class="vitals-tab__field" for="vitals-tab-spo2">
                {{ 'emr.s.spo2PercentLabel' | translate }}
                <p-inputnumber
                  inputId="vitals-tab-spo2"
                  formControlName="oxygenSaturation"
                  [minFractionDigits]="1"
                  [maxFractionDigits]="1"
                />
              </label>

              <label class="vitals-tab__field" for="vitals-tab-weight">
                {{ 'emr.s.weightKg' | translate }}
                <p-inputnumber inputId="vitals-tab-weight" formControlName="weightKg" [minFractionDigits]="1" [maxFractionDigits]="1" />
              </label>

              <label class="vitals-tab__field" for="vitals-tab-height">
                {{ 'emr.s.heightCm' | translate }}
                <p-inputnumber inputId="vitals-tab-height" formControlName="heightCm" [minFractionDigits]="1" [maxFractionDigits]="1" />
              </label>

              <label class="vitals-tab__field" for="vitals-tab-pain">
                {{ 'emr.s.painScore0102' | translate }}
                <p-inputnumber inputId="vitals-tab-pain" formControlName="painScore" [min]="0" [max]="10" />
              </label>

              <label class="vitals-tab__field" for="vitals-tab-glucose">
                {{ 'emr.s.bloodGlucoseMgDl' | translate }}
                <p-inputnumber inputId="vitals-tab-glucose" formControlName="bloodGlucose" />
              </label>

              <his-emr-clinical-lookup
                [source]="consciousnessSource"
                [label]="'emr.s.consciousnessLevel2' | translate"
                [item]="consciousnessItem()"
                (itemChange)="consciousnessItem.set($event)"
              />
              @if (!consciousnessItem()) {
                <gl-input [label]="'emr.s.consciousnessScoreOtherEGGcs15' | translate" formControlName="consciousnessScore" />
              }
              <gl-input [label]="'emr.s.notes' | translate" formControlName="notes" />

              @if (correcting()) {
                <gl-button variant="secondary" (pressed)="closeForm()">{{ 'emr.s.cancel' | translate }}</gl-button>
                <gl-button [loading]="recording()" [disabled]="!correctionReason()" (pressed)="submit()">
                  {{ 'emr.s.saveCorrection' | translate }}
                </gl-button>
              } @else {
                <gl-button [loading]="recording()" [disabled]="form.invalid" (pressed)="submit()">{{ 'emr.s.recordVitalSigns' | translate }}</gl-button>
              }
            </form>
          }
        }

        @if (loading() && readings().length === 0) {
          <p class="vitals-tab__meta">{{ 'emr.s.loadingVitalSigns' | translate }}</p>
        } @else if (latestReadings().length === 0) {
          <his-emr-empty
            [message]="'emr.s.noVitalSignsRecorded' | translate"
            [actionLabel]="canWrite() && !formOpen() ? ('emr.s.recordVitalSigns2' | translate) : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          <div class="vitals-tab__latest">
            @for (reading of latestReadings(); track reading.label) {
              <div class="vitals-tab__metric" [class.vitals-tab__metric--abnormal]="reading.abnormal">
                <span class="vitals-tab__metric-label">{{ reading.label }}</span>
                <span class="vitals-tab__metric-value">{{ reading.value }}</span>
              </div>
            }
          </div>
          @if (latest(); as reading) {
            @if (reading.abnormalFlags.length > 0) {
              <p class="vitals-tab__flags">{{ reading.abnormalFlags.join(' · ') }}</p>
            }
          }
        }
      </his-emr-section>

      @if (ewsTrend().length > 0) {
        <his-emr-section [heading]="'emr.s.earlyWarningScore' | translate" [subtitle]="ewsTrend()[0].result.source">
          <p class="vitals-tab__ews-latest">
            {{ 'emr.s.latestColon' | translate }} <strong>{{ ewsTrend()[0].result.total }}</strong>
            <small>({{ ewsTrend()[0].recordedAt | slice: 0 : 16 }})</small>
            @if (ewsTrend()[0].result.unscoredParameters.length > 0) {
              <span class="vitals-tab__ews-warning">
                {{ 'emr.s.ewsIncompleteParameters' | translate: { parameters: ewsTrend()[0].result.unscoredParameters.join('; ') } }}
              </span>
            }
          </p>
          <p class="vitals-tab__ews-history">
            @for (entry of ewsTrend(); track entry.vitalSignsId; let last = $last) {
              <span [class.vitals-tab__ews-incomplete]="entry.result.unscoredParameters.length > 0">
                {{ entry.result.total }}</span
              >{{ last ? '' : ' · ' }}
            }
            <small>{{ 'emr.s.newestFirst' | translate }}</small>
          </p>
        </his-emr-section>
      }

      <his-emr-section [heading]="'emr.s.trend' | translate">
        <label section-actions class="vitals-tab__field vitals-tab__trend-metric" for="vitals-tab-trend-metric">
          <p-select
            inputId="vitals-tab-trend-metric"
            [ngModel]="trendMetric()"
            (ngModelChange)="trendMetric.set($event)"
            [options]="trendMetrics"
            optionLabel="label"
            optionValue="value"
          />
        </label>
        @if (trendData().length < 2) {
          <his-emr-empty
            [message]="'emr.s.notEnoughReadingsToPlotATrend' | translate: { metric: trendMetricLabel() }"
            [hint]="'emr.s.twoOrMoreReadingsOfTheSameMeasurementAreNeed' | translate"
          />
        } @else {
          <div class="vitals-tab__chart">
            <gl-simple-chart type="line" [data]="trendData()" [label]="trendMetricLabel()" [ariaLabel]="'emr.s.vitalSignsTrendChart' | translate" />
          </div>
        }
      </his-emr-section>

      <his-emr-section [heading]="'emr.s.vitalSignsHistory' | translate" [count]="readings().length">
        @if (withdrawing(); as reading) {
          <div class="vitals-tab__withdraw">
            <p class="vitals-tab__correcting-title">
              {{ 'emr.s.withdrawReading' | translate: { time: (reading.recordedAt | slice: 0 : 16) } }}
            </p>
            <p class="vitals-tab__meta">{{ 'emr.s.withdrawHint' | translate }}</p>
            <his-emr-clinical-lookup
              [source]="eieReasonSource"
                [placeholder]="'emr.s.typeToSearch' | translate"
              [label]="'emr.s.correctionReason' | translate"
              [required]="true"
              [item]="withdrawReason()"
              (itemChange)="withdrawReason.set($event)"
            />
            <div class="vitals-tab__withdraw-actions">
              <gl-button variant="secondary" (pressed)="withdrawing.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
              <gl-button variant="danger" [loading]="recording()" [disabled]="!withdrawReason()" (pressed)="confirmWithdraw(reading)">
                {{ 'emr.s.enteredInErrorAction' | translate }}
              </gl-button>
            </div>
          </div>
        }
        @if (readings().length === 0) {
          <his-emr-empty [message]="'emr.s.noVitalSignsRecorded' | translate" />
        } @else {
          <p-table [value]="readings()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.recorded' | translate }}</th>
                <th>{{ 'emr.s.temp' | translate }}</th>
                <th>{{ 'emr.s.bp' | translate }}</th>
                <th>{{ 'emr.s.hr' | translate }}</th>
                <th>{{ 'emr.s.rr' | translate }}</th>
                <th>{{ 'emr.s.vitalSpo2' | translate }}</th>
                <th>{{ 'emr.s.bmi' | translate }}</th>
                <th>{{ 'emr.s.pain' | translate }}</th>
                <th>{{ 'emr.s.recordedBy' | translate }}</th>
                <th>{{ 'emr.s.flags' | translate }}</th>
                @if (canWrite()) {
                  <th><span class="vitals-tab__sr">{{ 'emr.s.actions' | translate }}</span></th>
                }
              </tr>
            </ng-template>
            <ng-template #body let-reading>
              <tr
                [class.gl-row--warning]="reading.abnormalFlags.length > 0 && !reading.enteredInErrorAt"
                [class.vitals-tab__row--withdrawn]="!!reading.enteredInErrorAt"
              >
                <td>
                  <span class="vitals-tab__when">{{ reading.recordedAt | slice: 0 : 16 }}</span>
                  @if (reading.enteredInErrorAt) {
                    <span class="vitals-tab__tag vitals-tab__tag--withdrawn">{{ 'emr.s.enteredInError' | translate }}</span>
                    <span class="vitals-tab__reason">{{ reading.enteredInErrorReason }}</span>
                  } @else if (reading.correctsVitalSignsId) {
                    <span class="vitals-tab__tag">{{ 'emr.s.correctedReading' | translate }}</span>
                  }
                </td>
                <td class="gl-numeric">{{ reading.temperatureCelsius ?? '—' }}</td>
                <td class="gl-numeric">{{ reading.systolicBloodPressure ?? '—' }}/{{ reading.diastolicBloodPressure ?? '—' }}</td>
                <td class="gl-numeric">{{ reading.heartRate ?? '—' }}</td>
                <td class="gl-numeric">{{ reading.respiratoryRate ?? '—' }}</td>
                <td class="gl-numeric">{{ reading.oxygenSaturation ?? '—' }}</td>
                <td class="gl-numeric">{{ reading.bmi ?? '—' }}</td>
                <td class="gl-numeric">{{ reading.painScore ?? '—' }}</td>
                <td>{{ reading.recordedByName || '—' }}</td>
                <td class="vitals-tab__meta">{{ reading.enteredInErrorAt ? '—' : reading.abnormalFlags.join(', ') || '—' }}</td>
                @if (canWrite()) {
                  <td class="vitals-tab__row-actions">
                    @if (!reading.enteredInErrorAt) {
                      <gl-button variant="secondary" (pressed)="startCorrection(reading)">{{ 'emr.s.correct' | translate }}</gl-button>
                      <gl-button variant="secondary" (pressed)="startWithdraw(reading)">{{ 'emr.s.enteredInErrorAction' | translate }}</gl-button>
                    }
                  </td>
                }
              </tr>
            </ng-template>
          </p-table>
          @if (hasMore()) {
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">{{ 'emr.s.loadOlderReadings' | translate }}</gl-button>
          }
        }
      </his-emr-section>
    </div>
  `,
})
export class VitalsTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly vitalSignsService = inject(VitalSignsService);
  private readonly encounterService = inject(EncounterService);
  private readonly toastService = inject(ToastService);
  private readonly permissionService = inject(PermissionService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly readings = signal<VitalSigns[]>([]);
  protected readonly ewsTrend = signal<PatientEws[]>([]);
  protected readonly encounters = signal<Encounter[]>([]);
  protected readonly loading = signal(false);
  protected readonly recording = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly formOpen = signal(false);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:vitals:write'));

  /** Readings that still count: a reading withdrawn as entered in error stays in the history only. */
  protected readonly current = computed(() => this.readings().filter((reading) => !reading.enteredInErrorAt));

  protected readonly latest = computed(() => this.current()[0] ?? null);

  protected readonly correcting = signal<VitalSigns | null>(null);
  protected readonly correctionReason = signal<ClinicalLookupItem | null>(null);
  protected readonly withdrawing = signal<VitalSigns | null>(null);
  protected readonly withdrawReason = signal<ClinicalLookupItem | null>(null);
  protected readonly eieReasonSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'reason-entered-in-error' };

  protected readonly latestRecordedLabel = computed(() => {
    const reading = this.latest();
    return reading ? `${reading.recordedAt.slice(0, 16).replace('T', ' ')} · ${reading.recordedByName ?? this.translate.instant('emr.s.unknownRecorder')}` : null;
  });

  protected readonly latestReadings = computed<LatestReading[]>(() => {
    const reading = this.latest();

    if (!reading) {
      return [];
    }

    const flags = reading.abnormalFlags ?? [];
    const flagged = (measurement: string) => flags.some((flag) => flag.toLowerCase().includes(measurement.toLowerCase()));
    const metrics: LatestReading[] = [];

    if (reading.systolicBloodPressure !== null && reading.diastolicBloodPressure !== null) {
      metrics.push({
        label: this.translate.instant('emr.s.bpMmhgLabel'),
        value: `${reading.systolicBloodPressure}/${reading.diastolicBloodPressure}`,
        abnormal: flagged('BP'),
      });
    }

    if (reading.heartRate !== null) {
      metrics.push({ label: this.translate.instant('emr.s.hrBpmLabel'), value: `${reading.heartRate}`, abnormal: flagged('Heart Rate') });
    }

    if (reading.respiratoryRate !== null) {
      metrics.push({ label: this.translate.instant('emr.s.rrPerMinLabel'), value: `${reading.respiratoryRate}`, abnormal: flagged('Respiratory') });
    }

    if (reading.temperatureCelsius !== null) {
      metrics.push({ label: this.translate.instant('emr.s.tempCelsiusShort'), value: `${reading.temperatureCelsius}`, abnormal: flagged('Temperature') });
    }

    if (reading.oxygenSaturation !== null) {
      metrics.push({ label: this.translate.instant('emr.s.spo2PercentLabel'), value: `${reading.oxygenSaturation}`, abnormal: flagged('Oxygen') });
    }

    if (reading.painScore !== null) {
      metrics.push({ label: this.translate.instant('emr.s.pain'), value: `${reading.painScore}/10`, abnormal: flagged('Pain') });
    }

    if (reading.weightKg !== null) {
      metrics.push({ label: this.translate.instant('emr.s.weightKg'), value: `${reading.weightKg}`, abnormal: false });
    }

    if (reading.heightCm !== null) {
      metrics.push({ label: this.translate.instant('emr.s.heightCm'), value: `${reading.heightCm}`, abnormal: false });
    }

    if (reading.bmi !== null) {
      metrics.push({ label: this.translate.instant('emr.s.bmi'), value: `${reading.bmi}`, abnormal: flagged('BMI') });
    }

    if (reading.bloodGlucose !== null) {
      metrics.push({ label: this.translate.instant('emr.s.glucoseMgDlLabel'), value: `${reading.bloodGlucose}`, abnormal: false });
    }

    if (reading.consciousnessScore) {
      metrics.push({ label: this.translate.instant('emr.s.consciousness'), value: reading.consciousnessScore, abnormal: false });
    }

    return metrics;
  });

  protected readonly encounterOptions = computed(() =>
    this.encounters().map((encounter) => ({
      label:
        encounter.status === 'InProgress'
          ? this.translate.instant('emr.s.openEncounterOption', { date: encounter.startedAt.slice(0, 10), reason: encounter.reason })
          : `${encounter.startedAt.slice(0, 10)} — ${encounter.reason}`,
      value: encounter.id,
    })),
  );

  protected readonly trendMetrics: { label: string; value: TrendMetric }[] = [
    { label: this.translate.instant('emr.s.heartRateBpm'), value: 'heartRate' },
    { label: this.translate.instant('emr.s.systolicBpMmhg'), value: 'systolicBloodPressure' },
    { label: this.translate.instant('emr.s.diastolicBpMmhg'), value: 'diastolicBloodPressure' },
    { label: this.translate.instant('emr.s.temperatureCelsiusLabel'), value: 'temperatureCelsius' },
    { label: this.translate.instant('emr.s.respiratoryRateMin'), value: 'respiratoryRate' },
    { label: this.translate.instant('emr.s.spo2PercentLabel'), value: 'oxygenSaturation' },
    { label: this.translate.instant('emr.s.weightKg'), value: 'weightKg' },
    { label: this.translate.instant('emr.s.bmi'), value: 'bmi' },
    { label: this.translate.instant('emr.s.bloodGlucoseMgDl'), value: 'bloodGlucose' },
    { label: this.translate.instant('emr.s.painScoreLabel'), value: 'painScore' },
  ];

  protected readonly trendMetric = signal<TrendMetric>('heartRate');

  protected readonly trendMetricLabel = computed(
    () => this.trendMetrics.find((metric) => metric.value === this.trendMetric())?.label ?? '',
  );

  // Readings arrive newest-first; the chart wants them chronological.
  protected readonly trendData = computed<SimpleChartDatum[]>(() => {
    const metric = this.trendMetric();

    return [...this.current()]
      .reverse()
      .filter((reading) => reading[metric] !== null)
      .map((reading) => ({ label: reading.recordedAt.slice(5, 16).replace('T', ' '), value: reading[metric] as number }));
  });

  private nextCursor: string | null = null;

  protected readonly consciousnessSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'consciousness-level' };
  protected readonly consciousnessItem = signal<ClinicalLookupItem | null>(null);

  protected readonly form = this.formBuilder.nonNullable.group({
    encounterId: [null as string | null, Validators.required],
    temperatureCelsius: [null as number | null],
    systolicBloodPressure: [null as number | null],
    diastolicBloodPressure: [null as number | null],
    heartRate: [null as number | null],
    respiratoryRate: [null as number | null],
    oxygenSaturation: [null as number | null],
    weightKg: [null as number | null],
    heightCm: [null as number | null],
    painScore: [null as number | null],
    bloodGlucose: [null as number | null],
    consciousnessScore: [''],
    notes: [''],
  });

  ngOnInit(): void {
    this.load(true);

    this.vitalSignsService.earlyWarningTrend(this.patientId).subscribe({
      next: (trend) => this.ewsTrend.set(trend),
      error: () => this.ewsTrend.set([]),
    });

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

  protected startCorrection(reading: VitalSigns): void {
    this.withdrawing.set(null);
    this.correctionReason.set(null);
    this.consciousnessItem.set(null);
    this.form.reset({
      encounterId: reading.encounterId,
      temperatureCelsius: reading.temperatureCelsius,
      systolicBloodPressure: reading.systolicBloodPressure,
      diastolicBloodPressure: reading.diastolicBloodPressure,
      heartRate: reading.heartRate,
      respiratoryRate: reading.respiratoryRate,
      oxygenSaturation: reading.oxygenSaturation,
      weightKg: reading.weightKg,
      heightCm: reading.heightCm,
      painScore: reading.painScore,
      bloodGlucose: reading.bloodGlucose,
      consciousnessScore: reading.consciousnessScore ?? '',
      notes: reading.notes ?? '',
    });
    this.correcting.set(reading);
    this.formOpen.set(true);
  }

  protected closeForm(): void {
    this.formOpen.set(false);
    if (this.correcting()) {
      this.correcting.set(null);
      this.resetForm(this.form.getRawValue().encounterId);
    }
  }

  protected startWithdraw(reading: VitalSigns): void {
    this.closeForm();
    this.withdrawReason.set(null);
    this.withdrawing.set(reading);
  }

  protected confirmWithdraw(reading: VitalSigns): void {
    const reason = this.withdrawReason();
    if (!reason) {
      return;
    }
    this.recording.set(true);
    this.vitalSignsService.markEnteredInError(reading.id, reason.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.readingWithdrawn'));
        this.recording.set(false);
        this.withdrawing.set(null);
        this.reload();
      },
      error: (error: { message?: string }) => {
        this.toastService.error(error?.message || this.translate.instant('emr.s.actionFailed'));
        this.recording.set(false);
      },
    });
  }

  protected submit(): void {
    const original = this.correcting();
    if (original) {
      this.correct(original);
    } else {
      this.record();
    }
  }

  private correct(original: VitalSigns): void {
    const reason = this.correctionReason();
    if (!reason) {
      return;
    }
    const value = this.form.getRawValue();
    this.recording.set(true);
    this.vitalSignsService
      .correct(original.id, {
        reasonItemId: reason.id,
        temperatureCelsius: value.temperatureCelsius,
        systolicBloodPressure: value.systolicBloodPressure,
        diastolicBloodPressure: value.diastolicBloodPressure,
        heartRate: value.heartRate,
        respiratoryRate: value.respiratoryRate,
        oxygenSaturation: value.oxygenSaturation,
        weightKg: value.weightKg,
        heightCm: value.heightCm,
        painScore: value.painScore,
        bloodGlucose: value.bloodGlucose,
        consciousnessScore: this.consciousnessItem() ? null : value.consciousnessScore || null,
        consciousnessLevelItemId: this.consciousnessItem()?.id ?? null,
        notes: value.notes || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('emr.s.readingCorrected'));
          this.recording.set(false);
          this.closeForm();
          this.reload();
        },
        error: (error: { message?: string }) => {
          this.toastService.error(error?.message || this.translate.instant('emr.s.actionFailed'));
          this.recording.set(false);
        },
      });
  }

  /** The history, the latest values and the early-warning trend all change when a reading is withdrawn. */
  private reload(): void {
    this.load(true);
    this.vitalSignsService.earlyWarningTrend(this.patientId).subscribe({
      next: (trend) => this.ewsTrend.set(trend),
      error: () => this.ewsTrend.set([]),
    });
  }

  private resetForm(encounterId: string | null): void {
    this.consciousnessItem.set(null);
    this.form.reset({
      encounterId,
      temperatureCelsius: null,
      systolicBloodPressure: null,
      diastolicBloodPressure: null,
      heartRate: null,
      respiratoryRate: null,
      oxygenSaturation: null,
      weightKg: null,
      heightCm: null,
      painScore: null,
      bloodGlucose: null,
      consciousnessScore: '',
      notes: '',
    });
  }

  private record(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.encounterId) {
      return;
    }

    this.recording.set(true);

    this.vitalSignsService
      .record({
        patientId: this.patientId,
        encounterId: value.encounterId,
        temperatureCelsius: value.temperatureCelsius,
        systolicBloodPressure: value.systolicBloodPressure,
        diastolicBloodPressure: value.diastolicBloodPressure,
        heartRate: value.heartRate,
        respiratoryRate: value.respiratoryRate,
        oxygenSaturation: value.oxygenSaturation,
        weightKg: value.weightKg,
        heightCm: value.heightCm,
        painScore: value.painScore,
        bloodGlucose: value.bloodGlucose,
        consciousnessScore: this.consciousnessItem() ? null : value.consciousnessScore || null,
        consciousnessLevelItemId: this.consciousnessItem()?.id ?? null,
        notes: value.notes || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('emr.s.vitalSignsRecordedToast'));
          this.resetForm(value.encounterId);
          this.recording.set(false);
          this.formOpen.set(false);
          this.reload();
        },
        error: () => {
          this.toastService.error(this.translate.instant('emr.s.failedToRecordVitalSigns'));
          this.recording.set(false);
        },
      });
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.readings.set([]);
    }

    this.loading.set(true);

    this.vitalSignsService.listForPatient(this.patientId, this.nextCursor).subscribe({
      next: (page) => {
        this.readings.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToLoadVitalSigns'));
        this.loading.set(false);
      },
    });
  }
}
