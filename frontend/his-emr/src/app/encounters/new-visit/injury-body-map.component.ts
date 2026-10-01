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
        <span class="injury-map__caption">{{ 'emr.s.selectedArea' | translate }}</span>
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
            <span class="injury-map__marker" [style.left.%]="point.x" [style.top.%]="point.y" aria-hidden="true"></span>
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
              <span class="injury-map__region-dot" aria-hidden="true"></span>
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

  protected sideKey(side: Laterality): string {
    return side === 'Left' ? 'emr.s.sideLeft' : 'emr.s.sideRight';
  }
}
