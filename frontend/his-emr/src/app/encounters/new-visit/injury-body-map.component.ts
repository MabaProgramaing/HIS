import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { Laterality } from '../../anatomical-findings/anatomical-finding.models';
import { BodyChartComponent } from '../../body-chart/body-chart.component';
import { BodyChartMark, ChartPoint } from '../../body-chart/body-chart.models';
import { BODY_REGIONS, BodyRegion, defaultInjuryPoint, injuryRegionAt } from './injury.models';

/** What the map reports: a region, which side, and where on the chart it was marked. */
export interface BodyRegionPick {
  region: BodyRegion;
  laterality: Laterality;
  point: ChartPoint;
}

/**
 * The intake body map: the same four-view body chart as the physiotherapy assessment, marked the same way. A
 * click anywhere places a numbered circle there and names its region and side; the arrow keys move the circle
 * being written. The regions as a list beside it are the keyboard path and the quick one when the exact spot
 * does not matter.
 */
@Component({
  selector: 'his-emr-injury-body-map',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, BodyChartComponent],
  template: `
    <div class="injury-map">
      <div class="injury-map__figure">
        <his-emr-body-chart [sites]="marks()" [selected]="current()" (add)="place($event)" (move)="place($event.point)" />
        <p class="injury-map__hint">{{ 'emr.s.bodyChartHint' | translate }}</p>
      </div>

      <ul class="injury-map__regions" role="list">
        @for (region of regions; track region.key) {
          <li>
            <button
              type="button"
              class="injury-map__region"
              [class.injury-map__region--active]="selected()?.key === region.key"
              [attr.aria-pressed]="selected()?.key === region.key"
              [disabled]="!available().has(region.structureCode)"
              (click)="pickFromList(region)"
            >
              <svg class="injury-map__region-icon" viewBox="0 0 24 24" aria-hidden="true">
                <path [attr.d]="regionIcon(region.key)" />
              </svg>
              {{ region.labelKey | translate }}
            </button>
          </li>
        }
      </ul>
    </div>
  `,
  styleUrl: './injury-body-map.component.scss',
})
export class InjuryBodyMapComponent {
  /** The region being edited, if any. */
  readonly selected = input<BodyRegion | null>(null);
  /** Structure codes the master actually has; a region without one cannot be recorded. */
  readonly available = input<ReadonlySet<string>>(new Set<string>());
  /** The circles to draw: the injuries already added, then the one being written. */
  readonly marks = input<readonly BodyChartMark[]>([]);
  /** The index in `marks` of the injury being written, which the arrow keys move; null when none is. */
  readonly current = input<number | null>(null);

  readonly picked = output<BodyRegionPick>();

  protected readonly regions = BODY_REGIONS;

  protected place(point: ChartPoint): void {
    const found = injuryRegionAt(point);
    if (found && this.available().has(found.region.structureCode)) {
      this.picked.emit({ ...found, point });
    }
  }

  protected pickFromList(region: BodyRegion): void {
    const laterality: Laterality = region.lateral ? 'Right' : 'NotApplicable';
    this.picked.emit({ region, laterality, point: defaultInjuryPoint(region, laterality) });
  }

  /** The Figma's glyph for each region: one stroked path, drawn in the button's own colour. */
  protected regionIcon(key: string): string {
    return REGION_ICONS[key] ?? REGION_ICONS['head'];
  }
}

const REGION_ICONS: Readonly<Record<string, string>> = {
  head: 'M12 3a5.5 5.5 0 0 1 5.5 5.5c0 2.6-1.5 4.6-3.5 5.3V17h-4v-3.2c-2-.7-3.5-2.7-3.5-5.3A5.5 5.5 0 0 1 12 3ZM8 21h8',
  neck: 'M8.5 3c0 2.8 1.4 4.5 3.5 4.5S15.5 5.8 15.5 3M9.5 7v6M14.5 7v6M4 21c.8-4 4-7 8-7s7.2 3 8 7',
  shoulder: 'M12 3.5a2.6 2.6 0 1 1 0 5.2 2.6 2.6 0 0 1 0-5.2ZM4 20v-5.5A4.5 4.5 0 0 1 8.5 10h7a4.5 4.5 0 0 1 4.5 4.5V20',
  arm: 'M4 19.5c1.6-5 3.6-8.6 6.5-10.8 2.2-1.6 4.6-1.6 6 .2l2.5 3.1-3 2.3-2-2.3c-1.6 1.3-3 3.6-4 7.5',
  chest: 'M12 4v16M8.5 6.5c-2.5.3-3.8 2.2-3.8 4.5M15.5 6.5c2.5.3 3.8 2.2 3.8 4.5M6.5 13c-.8 1.4-.8 3.2 0 4.6M17.5 13c.8 1.4.8 3.2 0 4.6',
  abdomen: 'M8 4h8a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2ZM12 4v16M6 10h12M6 15h12',
  back: 'M12 3v18M9 5.5h6M9.5 9.5h5M9.5 13.5h5M9 17.5h6',
  hip: 'M4 7c1.8 4.4 4.6 6.6 8 6.6S18.2 11.4 20 7M7 9.5v5.5l3 3.5M17 9.5v5.5l-3 3.5M10 18.5h4',
  leg: 'M9.5 3v8.5L8.5 21h3l1-6.5 1 6.5h3l-1-9.5V3',
};
