import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { InputNumberModule } from 'primeng/inputnumber';
import { ButtonComponent, InputComponent, SimpleChartComponent, SimpleChartDatum, ToastService } from '@greenland/his-shared';
import { VitalSigns } from '../../vital-signs/vital-signs.models';
import { VitalSignsService } from '../../vital-signs/vital-signs.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';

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

import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';

@Component({
  selector: 'his-emr-vitals-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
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
  ],
  template: `
    <div class="vitals-tab">
      <section class="vitals-tab__form">
        <h2>Record Vital Signs</h2>
        @if (encounters().length === 0) {
          <p class="vitals-tab__empty">Open an encounter first before recording vital signs.</p>
        } @else {
          <form [formGroup]="form" (ngSubmit)="record()">
            <label class="vitals-tab__field" for="vitals-tab-encounter">
              Encounter
              <p-select
                inputId="vitals-tab-encounter"
                formControlName="encounterId"
                [options]="encounterOptions()"
                optionLabel="label"
                optionValue="value"
                placeholder="Select encounter..."
              />
            </label>

            <label class="vitals-tab__field" for="vitals-tab-temp">
              Temperature (°C)
              <p-inputnumber inputId="vitals-tab-temp" formControlName="temperatureCelsius" [minFractionDigits]="1" [maxFractionDigits]="1" />
            </label>

            <label class="vitals-tab__field" for="vitals-tab-systolic">
              Systolic BP
              <p-inputnumber inputId="vitals-tab-systolic" formControlName="systolicBloodPressure" />
            </label>

            <label class="vitals-tab__field" for="vitals-tab-diastolic">
              Diastolic BP
              <p-inputnumber inputId="vitals-tab-diastolic" formControlName="diastolicBloodPressure" />
            </label>

            <label class="vitals-tab__field" for="vitals-tab-hr">
              Heart Rate
              <p-inputnumber inputId="vitals-tab-hr" formControlName="heartRate" />
            </label>

            <label class="vitals-tab__field" for="vitals-tab-rr">
              Respiratory Rate
              <p-inputnumber inputId="vitals-tab-rr" formControlName="respiratoryRate" />
            </label>

            <label class="vitals-tab__field" for="vitals-tab-spo2">
              SpO2 (%)
              <p-inputnumber inputId="vitals-tab-spo2" formControlName="oxygenSaturation" [minFractionDigits]="1" [maxFractionDigits]="1" />
            </label>

            <label class="vitals-tab__field" for="vitals-tab-weight">
              Weight (kg)
              <p-inputnumber inputId="vitals-tab-weight" formControlName="weightKg" [minFractionDigits]="1" [maxFractionDigits]="1" />
            </label>

            <label class="vitals-tab__field" for="vitals-tab-height">
              Height (cm)
              <p-inputnumber inputId="vitals-tab-height" formControlName="heightCm" [minFractionDigits]="1" [maxFractionDigits]="1" />
            </label>

            <label class="vitals-tab__field" for="vitals-tab-pain">
              Pain Score (0-10)
              <p-inputnumber inputId="vitals-tab-pain" formControlName="painScore" [min]="0" [max]="10" />
            </label>

            <label class="vitals-tab__field" for="vitals-tab-glucose">
              Blood Glucose (mg/dL)
              <p-inputnumber inputId="vitals-tab-glucose" formControlName="bloodGlucose" />
            </label>

            <his-emr-clinical-lookup [source]="consciousnessSource" label="Consciousness Level"
              [item]="consciousnessItem()" (itemChange)="consciousnessItem.set($event)" />
            @if (!consciousnessItem()) {
              <gl-input label="Consciousness Score (other — e.g. GCS 15)" formControlName="consciousnessScore" />
            }
            <gl-input label="Notes" formControlName="notes" />

            <gl-button [loading]="recording()" [disabled]="form.invalid" (pressed)="record()">Record Vital Signs</gl-button>
          </form>
        }
      </section>

      <section>
        <h2>Trends</h2>
        @if (trendData().length < 2) {
          <p class="vitals-tab__empty">Record at least two readings of a metric to see its trend.</p>
        } @else {
          <label class="vitals-tab__field vitals-tab__trend-metric" for="vitals-tab-trend-metric">
            Metric
            <p-select
              inputId="vitals-tab-trend-metric"
              [ngModel]="trendMetric()"
              (ngModelChange)="trendMetric.set($event)"
              [options]="trendMetrics"
              optionLabel="label"
              optionValue="value"
              fluid
            />
          </label>
          <div class="vitals-tab__chart">
            <gl-simple-chart type="line" [data]="trendData()" [label]="trendMetricLabel()" ariaLabel="Vital signs trend chart" />
          </div>
        }
      </section>

      <section>
        <h2>Vital Signs History</h2>
        @if (loading()) {
          <p>Loading...</p>
        } @else if (readings().length === 0) {
          <p class="vitals-tab__empty">No vital signs recorded.</p>
        } @else {
          <p-table [value]="readings()">
            <ng-template #header>
              <tr>
                <th>Date</th><th>Temp</th><th>BP</th><th>HR</th><th>RR</th><th>SpO2</th><th>BMI</th><th>Pain</th><th>Flags</th>
              </tr>
            </ng-template>
            <ng-template #body let-reading>
              <tr [class.vitals-tab__row--abnormal]="reading.abnormalFlags.length > 0">
                <td>{{ reading.recordedAt | slice: 0 : 16 }}</td>
                <td>{{ reading.temperatureCelsius ?? '—' }}</td>
                <td>{{ reading.systolicBloodPressure ?? '—' }}/{{ reading.diastolicBloodPressure ?? '—' }}</td>
                <td>{{ reading.heartRate ?? '—' }}</td>
                <td>{{ reading.respiratoryRate ?? '—' }}</td>
                <td>{{ reading.oxygenSaturation ?? '—' }}</td>
                <td>{{ reading.bmi ?? '—' }}</td>
                <td>{{ reading.painScore ?? '—' }}</td>
                <td>{{ reading.abnormalFlags.join(', ') }}</td>
              </tr>
            </ng-template>
          </p-table>
          @if (hasMore()) {
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">Load more</gl-button>
          }
        }
      </section>
    </div>
  `,
})
export class VitalsTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly vitalSignsService = inject(VitalSignsService);
  private readonly encounterService = inject(EncounterService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly readings = signal<VitalSigns[]>([]);
  protected readonly encounters = signal<Encounter[]>([]);
  protected readonly loading = signal(false);
  protected readonly recording = signal(false);
  protected readonly hasMore = signal(false);

  protected readonly encounterOptions = computed(() =>
    this.encounters().map((encounter) => ({ label: `${encounter.startedAt.slice(0, 10)} — ${encounter.reason}`, value: encounter.id })),
  );

  protected readonly trendMetrics: { label: string; value: TrendMetric }[] = [
    { label: 'Heart Rate (bpm)', value: 'heartRate' },
    { label: 'Systolic BP (mmHg)', value: 'systolicBloodPressure' },
    { label: 'Diastolic BP (mmHg)', value: 'diastolicBloodPressure' },
    { label: 'Temperature (°C)', value: 'temperatureCelsius' },
    { label: 'Respiratory Rate (/min)', value: 'respiratoryRate' },
    { label: 'SpO2 (%)', value: 'oxygenSaturation' },
    { label: 'Weight (kg)', value: 'weightKg' },
    { label: 'BMI', value: 'bmi' },
    { label: 'Blood Glucose (mg/dL)', value: 'bloodGlucose' },
    { label: 'Pain Score', value: 'painScore' },
  ];

  protected readonly trendMetric = signal<TrendMetric>('heartRate');

  protected readonly trendMetricLabel = computed(
    () => this.trendMetrics.find((metric) => metric.value === this.trendMetric())?.label ?? '',
  );

  // Readings arrive newest-first; the chart wants them chronological.
  protected readonly trendData = computed<SimpleChartDatum[]>(() => {
    const metric = this.trendMetric();

    return [...this.readings()]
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

    this.encounterService.listForPatient(this.patientId, null, 50).subscribe((page) => {
      this.encounters.set([...page.items]);
    });
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected record(): void {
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
        consciousnessScore: this.consciousnessItem() ? null : (value.consciousnessScore || null),
        consciousnessLevelItemId: this.consciousnessItem()?.id ?? null,
        notes: value.notes || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Vital signs recorded.');
          this.consciousnessItem.set(null);
          this.form.reset({
            encounterId: null,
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
          this.recording.set(false);
          this.load(true);
        },
        error: () => {
          this.toastService.error('Failed to record vital signs.');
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
        this.toastService.error('Failed to load vital signs.');
        this.loading.set(false);
      },
    });
  }
}
