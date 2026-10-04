import {
  ChangeDetectionStrategy,
  Component,
  computed,
  input,
  output,
} from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { VitalSigns } from '../../vital-signs/vital-signs.models';

interface VitalTile {
  key: string;
  labelKey: string;
  icon: string;
  tone: string;
  value: string;
  unit: string;
  abnormal: boolean;
}

/**
 * Profile card: the latest set of vital signs as four tiles -- blood pressure, heart rate,
 * temperature and SpO2 (Figma "Vital Sign (Latest)"). A reading the recording flagged abnormal
 * is drawn in the danger colour, so a glance shows which one is off.
 */
@Component({
  selector: 'his-emr-vitals-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe],
  template: `
    <section class="pf-card pf-card--rail">
      <header class="pf-card__head">
        <span class="pf-badge pf-badge--sm" aria-hidden="true"
          ><i class="pi pi-wave-pulse"></i
        ></span>
        <h2 class="pf-card__title pf-card__title--sm">
          {{ 'emr.s.vitalSignsLatest' | translate }}
        </h2>
        <span class="pf-card__end">
          <button
            type="button"
            class="pf-link"
            (click)="openTab.emit('vitals')"
          >
            {{ 'emr.s.viewAll' | translate }}
            <i class="pi pi-arrow-right" aria-hidden="true"></i>
          </button>
        </span>
      </header>

      @if (tiles().length > 0) {
        <div class="vt">
          @for (tile of tiles(); track tile.key) {
            <div
              class="vt__tile pf-tile"
              [class.vt__tile--abnormal]="tile.abnormal"
            >
              <span class="vt__name">
                <span
                  class="vt__icon vt__icon--{{ tile.tone }}"
                  aria-hidden="true"
                  ><i class="pi {{ tile.icon }}"></i
                ></span>
                {{ tile.labelKey | translate }}
              </span>
              <span class="vt__value">{{ tile.value }}</span>
              <span class="vt__unit">{{ tile.unit }}</span>
            </div>
          }
        </div>
      } @else {
        <p class="pf-empty">{{ 'emr.s.noVitalSignsRecorded' | translate }}</p>
      }
    </section>
  `,
  styles: `
    .vt {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(62px, 1fr));
      gap: 5px;
    }

    .vt__tile {
      display: flex;
      flex-direction: column;
      align-items: center;
      padding: 6px 4px;
      font-size: 10px;
      line-height: 16px;
      text-align: center;
    }

    .vt__tile--abnormal {
      border-color: var(--gl-color-danger-border);
      background: var(--gl-color-danger-bg);

      .vt__value {
        color: var(--gl-color-danger-fg);
      }
    }

    .vt__name {
      display: inline-flex;
      align-items: center;
      gap: 4px;
      font-weight: 600;
      white-space: nowrap;
    }

    .vt__icon {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      width: 18px;
      height: 18px;
      border-radius: 50%;
      font-size: 10px;
    }

    .vt__icon--danger {
      background: var(--gl-color-danger-bg);
      color: var(--gl-color-danger);
    }

    .vt__icon--info {
      background: var(--gl-color-accent-lighter);
      color: var(--gl-color-accent-strong);
    }

    .vt__icon--warning {
      background: var(--gl-color-warning-bg);
      color: var(--gl-color-warning);
    }

    .vt__value {
      margin-top: 6px;
      font-weight: 600;
    }

    .vt__unit {
      color: var(--gl-color-text-muted);
      font-weight: 500;
    }
  `,
})
export class VitalsCardComponent {
  readonly vitals = input<VitalSigns | null>(null);
  readonly openTab = output<string>();

  protected readonly tiles = computed<VitalTile[]>(() => {
    const v = this.vitals();

    if (!v) {
      return [];
    }

    const flags = (v.abnormalFlags ?? []).map((flag) => flag.toLowerCase());
    const flagged = (measurement: string) =>
      flags.some((flag) => flag.includes(measurement));
    const tiles: VitalTile[] = [];

    if (v.systolicBloodPressure !== null && v.diastolicBloodPressure !== null) {
      tiles.push({
        key: 'bp',
        labelKey: 'emr.s.vitalBp',
        icon: 'pi-heart-fill',
        tone: 'danger',
        value: `${v.systolicBloodPressure}/${v.diastolicBloodPressure}`,
        unit: 'mmHg',
        abnormal: flagged('bloodpressure'),
      });
    }

    if (v.heartRate !== null) {
      tiles.push({
        key: 'hr',
        labelKey: 'emr.s.vitalHeartRate',
        icon: 'pi-heart',
        tone: 'info',
        value: `${v.heartRate}`,
        unit: 'bpm',
        abnormal: flagged('heartrate'),
      });
    }

    if (v.temperatureCelsius !== null) {
      tiles.push({
        key: 'temp',
        labelKey: 'emr.s.vitalTemperature',
        icon: 'pi-sun',
        tone: 'warning',
        value: `${v.temperatureCelsius}`,
        unit: '°C',
        abnormal: flagged('temperature'),
      });
    }

    if (v.oxygenSaturation !== null) {
      tiles.push({
        key: 'spo2',
        labelKey: 'emr.s.vitalSpo2',
        icon: 'pi-cloud',
        tone: 'info',
        value: `${v.oxygenSaturation}`,
        unit: '%',
        abnormal: flagged('oxygensaturation'),
      });
    }

    return tiles;
  });
}
