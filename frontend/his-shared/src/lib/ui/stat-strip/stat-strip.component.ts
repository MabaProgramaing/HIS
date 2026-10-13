import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { SkeletonModule } from 'primeng/skeleton';
import { StatTileTone } from '../stat-tile/stat-tile.component';

/** One label/value pair in the strip. */
export interface StatStripEntry {
  readonly label: string;
  /** `null` is "not arrived yet" and renders a skeleton; `0` is a real, known zero. */
  readonly value: string | number | null;
  readonly tone?: StatTileTone;
  /** Makes the value a link into the list it counts. */
  readonly route?: string | readonly unknown[];
  readonly queryParams?: Record<string, string>;
  /**
   * Keeps the entry on screen at zero. Off by default, which is the point of this component: a
   * figure of zero is usually the absence of a problem and does not need saying.
   */
  readonly always?: boolean;
}

/**
 * The facts about one record, as a dense run of label/value pairs across the top of its page.
 *
 * <p>
 * This exists because of what a wall of tiles looks like when the news is good. The Item 360 page
 * opened with six `gl-stat-tile`s -- each a bordered card about 94px tall with a 30px figure in it
 * -- and on a real item five of the six read <b>0</b>: nothing quarantined, nothing expiring, no
 * recalls. Half a screenful of furniture to report that nothing is wrong. Tiles are the right
 * primitive on a dashboard, where a count <i>is</i> the day's work and the tile is the way into it;
 * they are the wrong primitive for the header of a record, where the figures are context for the
 * thing you came to read.
 * </p>
 *
 * <p>
 * So a zero hides unless the entry is marked <code>always</code>. The quantity actually on hand is
 * worth stating at zero, because zero stock is itself the news; "0 recalls" is not. That judgement
 * belongs to the page, which is why it is a flag per entry rather than a rule in here.
 * </p>
 *
 * <p>
 * An entry with a <code>route</code> makes its value a link, so the strip loses none of the tile's
 * way through to the rows behind a number. `null` still renders a skeleton rather than a confident
 * zero, for the same reason the tile does: a figure that has not arrived must not look like a
 * figure that has.
 * </p>
 *
 * <p>
 * The whole strip disappears when nothing survives filtering, rather than leaving a pair of empty
 * rules across the page.
 * </p>
 */
@Component({
  selector: 'gl-stat-strip',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, SkeletonModule],
  template: `
    @if (visible().length > 0) {
      <dl class="gl-stat-strip" [attr.aria-label]="ariaLabel() || null">
        @for (entry of visible(); track entry.label) {
          <div class="gl-stat-strip__fact" [class]="toneClass(entry)">
            <dt class="gl-stat-strip__label">{{ entry.label }}</dt>
            <dd class="gl-stat-strip__value">
              @if (entry.value === null) {
                <p-skeleton width="2.5rem" height="1.25rem" />
              } @else if (entry.route) {
                <a [routerLink]="entry.route" [queryParams]="entry.queryParams ?? null">{{ entry.value }}</a>
              } @else {
                {{ entry.value }}
              }
            </dd>
          </div>
        }
      </dl>
    }
  `,
  styleUrl: './stat-strip.component.scss',
})
export class StatStripComponent {
  readonly entries = input<readonly StatStripEntry[]>([]);
  readonly ariaLabel = input<string>('');

  /**
   * A zero drops out unless the page asked to keep it. A value still loading (`null`) stays, so the
   * strip does not change width as its figures land.
   */
  protected readonly visible = computed<readonly StatStripEntry[]>(() =>
    this.entries().filter((entry) => entry.always || entry.value === null || !isZero(entry.value)),
  );

  protected toneClass(entry: StatStripEntry): string {
    const tone = entry.tone ?? 'neutral';
    return tone === 'neutral' ? '' : `gl-stat-strip__fact--${tone}`;
  }
}

/** `'0'` from a formatted figure counts as zero too, but `'0 of 4'` and `'—'` do not. */
function isZero(value: string | number): boolean {
  return typeof value === 'number' ? value === 0 : value.trim() === '0';
}
