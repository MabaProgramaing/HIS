import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { Laterality } from '../../anatomical-findings/anatomical-finding.models';
import { BODY_REGIONS, BodyRegion } from './injury.models';

/** What the map reports: a region, and for a lateral one, which side was pointed at. */
export interface BodyRegionPick {
  region: BodyRegion;
  laterality: Laterality;
}

interface Hotspot {
  id: string;
  region: BodyRegion;
  x: number;
  y: number;
  /** The patient's side this point stands for; null on a midline region. */
  side: Laterality | null;
}

/**
 * The intake body map: an anterior silhouette with a hotspot per region, and the same regions as a
 * list beside it. The list is the accessible path (and the only one for the back, which a front view
 * cannot show); the silhouette is the fast one, and pointing at a limb also answers "which side".
 *
 * The silhouette faces the reader, so the patient's right is on the viewer's left.
 */
@Component({
  selector: 'his-emr-injury-body-map',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe],
  template: `
    <div class="injury-map">
      <div class="injury-map__figure">
        <div class="injury-map__silhouette">
          <img src="/brand/body-silhouette.png" alt="" width="143" height="364" />

          @for (spot of hotspots; track spot.id) {
            <button
              type="button"
              class="injury-map__hotspot"
              [style.left.%]="spot.x"
              [style.top.%]="spot.y"
              [attr.aria-label]="(spot.region.labelKey | translate) + (spot.side ? ' (' + (sideKey(spot.side) | translate) + ')' : '')"
              (click)="picked.emit({ region: spot.region, laterality: spot.side ?? 'NotApplicable' })"
            ></button>
          }

          @if (marker(); as point) {
            <span class="injury-map__marker" [style.left.%]="point.x" [style.top.%]="point.y" aria-hidden="true">
              <span class="injury-map__caption" [class.injury-map__caption--left]="point.x > 50">
                <span class="injury-map__arrow"></span>{{ 'emr.s.selectedArea' | translate }}
              </span>
            </span>
          }
        </div>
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
              (click)="picked.emit({ region, laterality: region.lateral ? 'Right' : 'NotApplicable' })"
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
  readonly laterality = input<Laterality>('NotApplicable');
  /** Structure codes the master actually has; a region without one cannot be recorded. */
  readonly available = input<ReadonlySet<string>>(new Set<string>());

  readonly picked = output<BodyRegionPick>();

  protected readonly regions = BODY_REGIONS;

  /** A lateral region has two hotspots; the one on the viewer's left is the patient's right. */
  protected readonly hotspots: readonly Hotspot[] = BODY_REGIONS.filter((region) => !region.hidden).flatMap(
    (region): Hotspot[] =>
      region.lateral
        ? [
            { id: `${region.key}-r`, region, x: region.x, y: region.y, side: 'Right' },
            { id: `${region.key}-l`, region, x: 100 - region.x, y: region.y, side: 'Left' },
          ]
        : [{ id: region.key, region, x: region.x, y: region.y, side: null }],
  );

  protected readonly marker = computed(() => {
    const region = this.selected();

    if (!region || region.hidden) {
      return null;
    }

    return region.lateral && this.laterality() === 'Left'
      ? { x: 100 - region.x, y: region.y }
      : { x: region.x, y: region.y };
  });

  /** The Figma's glyph for each region: one stroked path, drawn in the button's own colour. */
  protected regionIcon(key: string): string {
    return REGION_ICONS[key] ?? REGION_ICONS['head'];
  }

  protected sideKey(side: Laterality): string {
    return side === 'Left' ? 'emr.s.sideLeft' : 'emr.s.sideRight';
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
