import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { ApiClient, ToastService } from '@greenland/his-shared';
import { SectionCardComponent } from '../../shared/section-card.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';

interface GrowthPoint {
  ageMonths: number;
  value: number;
  recordedAt: string;
}

interface GrowthCurvePoint {
  ageMonths: number;
  p3: number;
  p15: number;
  p50: number;
  p85: number;
  p97: number;
}

interface GrowthChart {
  measure: string;
  sex: string;
  ageMonthsNow: number;
  measurements: GrowthPoint[];
  referenceCurves: GrowthCurvePoint[];
  referenceSource: string | null;
}

const MEASURES = [
  { labelKey: 'emr.s.weightForAge', value: 'WeightForAge' },
  { labelKey: 'emr.s.heightForAge', value: 'HeightForAge' },
  { labelKey: 'emr.s.bmiForAge', value: 'BmiForAge' },
];

const WIDTH = 720;
const HEIGHT = 380;
const PAD = 44;

/**
 * The paediatric growth chart (spec §46). The child's measurements come from recorded vitals; the
 * percentile curves come from whatever standard the hospital has loaded under Growth References.
 * With no reference loaded the chart still plots the child's own trajectory and says the curves are
 * missing -- it never invents them, because a wrong percentile curve misclassifies every child at
 * once.
 */
@Component({
  selector: 'his-emr-growth-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, DatePipe, FormsModule, SelectModule, SectionCardComponent, EmptyStateComponent],
  template: `
    <div class="growth-tab">
      <his-emr-section [heading]="'emr.s.growthChart' | translate" [subtitle]="chart()?.referenceSource ?? ('emr.s.noReferenceStandardLoaded' | translate)">
        <label section-actions class="growth-tab__measure" for="growth-measure">
          <p-select
            inputId="growth-measure"
            [options]="measures()"
            optionLabel="label"
            optionValue="value"
            [ngModel]="measure()"
            [ngModelOptions]="{ standalone: true }"
            (ngModelChange)="setMeasure($event)"
          />
        </label>

        @if (loading()) {
          <p class="growth-tab__meta">{{ 'emr.s.loadingTheChart' | translate }}</p>
        } @else if (tooOld()) {
          <his-emr-empty
            [message]="'emr.s.growthChartsApplyToPatientsUnder19' | translate"
            [hint]="'emr.s.thisPatientSRecordedDateOfBirthPutsThemOutsi' | translate"
          />
        } @else if (chart(); as data) {
          @if (data.measurements.length === 0) {
            <his-emr-empty
              [message]="'emr.s.noMeasurementsToPlot' | translate"
              [hint]="'emr.s.growthMeasurementsHint' | translate"
            />
          } @else {
            @if (data.referenceCurves.length === 0) {
              <p class="growth-tab__warning">
                {{ 'emr.s.noPercentileReferenceLoadedFor' | translate: { sex: ('emr.s.sex' + data.sex | translate), measure: measureLabel() } }}
              </p>
            }

            <svg
              class="growth-tab__chart"
              [attr.viewBox]="'0 0 ' + width + ' ' + height"
              role="img"
              [attr.aria-label]="'emr.s.growthChartFor' | translate: { measure: measureLabel() }"
            >
              <!-- axes -->
              <line [attr.x1]="pad" [attr.y1]="height - pad" [attr.x2]="width - 8" [attr.y2]="height - pad" class="growth-tab__axis" />
              <line [attr.x1]="pad" [attr.y1]="8" [attr.x2]="pad" [attr.y2]="height - pad" class="growth-tab__axis" />

              @for (tick of xTicks(); track tick.value) {
                <text [attr.x]="tick.x" [attr.y]="height - pad + 16" class="growth-tab__tick" text-anchor="middle">
                  {{ tick.label }}
                </text>
              }
              @for (tick of yTicks(); track tick.value) {
                <text [attr.x]="pad - 6" [attr.y]="tick.y + 4" class="growth-tab__tick" text-anchor="end">{{ tick.label }}</text>
                <line [attr.x1]="pad" [attr.y1]="tick.y" [attr.x2]="width - 8" [attr.y2]="tick.y" class="growth-tab__grid" />
              }

              <!-- percentile band and curves -->
              @if (bandPath(); as band) {
                <path [attr.d]="band" class="growth-tab__band" />
              }
              @for (curve of curvePaths(); track curve.name) {
                <path [attr.d]="curve.path" class="growth-tab__curve" [class.growth-tab__curve--median]="curve.name === 'P50'" />
                @if (curve.labelPos; as pos) {
                  <text [attr.x]="pos.x" [attr.y]="pos.y" class="growth-tab__curve-label">{{ curve.name }}</text>
                }
              }

              <!-- the child -->
              @if (patientPath(); as path) {
                <path [attr.d]="path" class="growth-tab__patient-line" />
              }
              @for (point of patientPoints(); track point.recordedAt) {
                <circle [attr.cx]="point.x" [attr.cy]="point.y" r="4" class="growth-tab__point">
                  <title>{{
                    'emr.s.growthPointTitle'
                      | translate: { value: point.value, age: point.ageMonths, date: (point.recordedAt | date: 'mediumDate') }
                  }}</title>
                </circle>
              }
            </svg>

            <p class="growth-tab__meta">
              {{ 'emr.s.growthChartAxisMeta' | translate: { count: data.measurements.length, unit: unitLabel() } }}
            </p>
          }
        }
      </his-emr-section>
    </div>
  `,
})
export class GrowthTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;
  @Input() patientAgeYears: number | null = null;

  private readonly apiClient = inject(ApiClient);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly measures = computed(() => {
    this.translate.currentLang();
    return MEASURES.map((m) => ({ label: this.translate.instant(m.labelKey), value: m.value }));
  });
  protected readonly measure = signal('WeightForAge');
  protected readonly chart = signal<GrowthChart | null>(null);
  protected readonly loading = signal(false);

  protected readonly width = WIDTH;
  protected readonly height = HEIGHT;
  protected readonly pad = PAD;

  protected readonly tooOld = computed(() => (this.chart()?.ageMonthsNow ?? 0) > 228);

  protected readonly measureLabel = computed(
    () => this.measures().find((m) => m.value === this.measure())?.label ?? this.measure(),
  );

  protected readonly unitLabel = computed(() =>
    this.measure() === 'WeightForAge' ? 'kg' : this.measure() === 'HeightForAge' ? 'cm' : 'kg/m²',
  );

  /** Plot domain: the child's window with headroom, clipped to what the data covers. */
  private readonly domain = computed(() => {
    const data = this.chart();

    if (!data) {
      return null;
    }

    const ages = [
      ...data.measurements.map((m) => m.ageMonths),
      ...(data.referenceCurves.length > 0 ? [data.ageMonthsNow + 6] : []),
    ];
    const values = [
      ...data.measurements.map((m) => m.value),
      ...data.referenceCurves.flatMap((c) => [c.p3, c.p97]),
    ];

    if (ages.length === 0 || values.length === 0) {
      return null;
    }

    const maxAge = Math.max(12, ...ages);
    const relevantCurves = data.referenceCurves.filter((c) => c.ageMonths <= maxAge);
    const relevantValues = [
      ...data.measurements.map((m) => m.value),
      ...relevantCurves.flatMap((c) => [c.p3, c.p97]),
    ];

    return {
      maxAge,
      minValue: Math.max(0, Math.min(...relevantValues) * 0.9),
      maxValue: Math.max(...relevantValues) * 1.05,
    };
  });

  protected readonly xTicks = computed(() => {
    const domain = this.domain();

    if (!domain) {
      return [];
    }

    const step = domain.maxAge <= 24 ? 3 : domain.maxAge <= 72 ? 12 : 24;
    const ticks: { value: number; x: number; label: string }[] = [];

    for (let age = 0; age <= domain.maxAge; age += step) {
      const label =
        step >= 12 ? this.translate.instant('emr.s.ageYearsTick', { n: age / 12 }) : this.translate.instant('emr.s.ageMonthsTick', { n: age });
      ticks.push({ value: age, x: this.x(age), label });
    }

    return ticks;
  });

  protected readonly yTicks = computed(() => {
    const domain = this.domain();

    if (!domain) {
      return [];
    }

    const span = domain.maxValue - domain.minValue;
    const step = span <= 10 ? 2 : span <= 30 ? 5 : span <= 80 ? 10 : 20;
    const ticks: { value: number; y: number; label: string }[] = [];

    for (let value = Math.ceil(domain.minValue / step) * step; value <= domain.maxValue; value += step) {
      ticks.push({ value, y: this.y(value), label: `${value}` });
    }

    return ticks;
  });

  protected readonly curvePaths = computed(() => {
    const data = this.chart();
    const domain = this.domain();

    if (!data || !domain || data.referenceCurves.length === 0) {
      return [];
    }

    const inRange = data.referenceCurves.filter((c) => c.ageMonths <= domain.maxAge);

    return (['p3', 'p15', 'p50', 'p85', 'p97'] as const).map((key) => {
      const points = inRange.map((c) => ({ x: this.x(c.ageMonths), y: this.y(c[key]) }));
      const last = points[points.length - 1];

      return {
        name: key.toUpperCase(),
        path: points.map((p, i) => `${i === 0 ? 'M' : 'L'}${p.x.toFixed(1)},${p.y.toFixed(1)}`).join(' '),
        labelPos: last ? { x: last.x + 4, y: last.y } : null,
      };
    });
  });

  /** The P3–P97 corridor, shaded so "inside the band" reads at a glance. */
  protected readonly bandPath = computed(() => {
    const data = this.chart();
    const domain = this.domain();

    if (!data || !domain || data.referenceCurves.length === 0) {
      return null;
    }

    const inRange = data.referenceCurves.filter((c) => c.ageMonths <= domain.maxAge);
    const top = inRange.map((c) => `L${this.x(c.ageMonths).toFixed(1)},${this.y(c.p97).toFixed(1)}`);
    const bottom = [...inRange].reverse().map((c) => `L${this.x(c.ageMonths).toFixed(1)},${this.y(c.p3).toFixed(1)}`);

    if (top.length === 0) {
      return null;
    }

    return `M${top[0].slice(1)} ${top.slice(1).join(' ')} ${bottom.join(' ')} Z`;
  });

  protected readonly patientPoints = computed(() => {
    const data = this.chart();
    const domain = this.domain();

    if (!data || !domain) {
      return [];
    }

    return data.measurements.map((m) => ({
      ...m,
      x: this.x(m.ageMonths),
      y: this.y(m.value),
    }));
  });

  protected readonly patientPath = computed(() => {
    const points = this.patientPoints();

    if (points.length < 2) {
      return null;
    }

    return points.map((p, i) => `${i === 0 ? 'M' : 'L'}${p.x.toFixed(1)},${p.y.toFixed(1)}`).join(' ');
  });

  ngOnInit(): void {
    this.load();
  }

  protected setMeasure(measure: string): void {
    this.measure.set(measure);
    this.load();
  }

  private x(ageMonths: number): number {
    const domain = this.domain();

    if (!domain) {
      return PAD;
    }

    return PAD + ((WIDTH - PAD - 12) * ageMonths) / domain.maxAge;
  }

  private y(value: number): number {
    const domain = this.domain();

    if (!domain || domain.maxValue === domain.minValue) {
      return HEIGHT - PAD;
    }

    return HEIGHT - PAD - ((HEIGHT - PAD - 12) * (value - domain.minValue)) / (domain.maxValue - domain.minValue);
  }

  private load(): void {
    this.loading.set(true);

    this.apiClient
      .get<GrowthChart>(`/emr/reference/growth-chart/${this.patientId}`, { measure: this.measure() })
      .subscribe({
        next: (chart) => {
          this.chart.set(chart);
          this.loading.set(false);
        },
        error: () => {
          this.toastService.error(this.translate.instant('emr.s.failedToLoadGrowthChart'));
          this.loading.set(false);
        },
      });
  }
}
