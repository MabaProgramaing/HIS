import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { StatTileTone } from '../stat-tile/stat-tile.component';

/** One queue with something in it: what is waiting, how much, and the list that shows it. */
export interface WorkQueueRow {
  /** Already translated -- a shared component takes plain strings, like ModuleNavItem does. */
  readonly label: string;
  readonly count: number;
  /** App-relative route. The queue's own default filter is expected to match the count. */
  readonly route: string;
  readonly queryParams?: Record<string, string> | null;
  readonly icon?: string | null;
  readonly tone?: StatTileTone;
}

/**
 * The work waiting for this user, as a list rather than a wall of tiles.
 *
 * <p>
 * A stat tile answers "how are we doing"; this answers "what do I have to do next", which is a
 * different question and wants a different shape -- one scannable row per queue, newest concern
 * first, each row the way into the list behind it. Tiles are for the figures that are always there
 * whatever their value; rows are for queues, which are only worth a line when they have something
 * in them.
 * </p>
 *
 * <p>
 * <b>The caller passes only non-empty queues.</b> An empty queue is not waiting work, and a list of
 * zeroes is the thing this exists to replace. The component therefore renders nothing at all when
 * handed nothing, and the host decides what "all clear" looks like in its own layout.
 * </p>
 *
 * <p>
 * Permission filtering is the caller's job too, for the same reason it is in the sidebar: only the
 * app knows which permission guards each route, and a row leading somewhere the caller cannot open
 * is worse than no row.
 * </p>
 */
@Component({
  selector: 'gl-work-queue-list',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink],
  template: `
    @if (rows().length > 0) {
      <ul class="gl-work-queue" [attr.aria-label]="ariaLabel()">
        @for (row of rows(); track row.route) {
          <li class="gl-work-queue__item">
            <a
              class="gl-work-queue__link"
              [class]="'gl-work-queue__link--' + (row.tone ?? 'neutral')"
              [routerLink]="row.route"
              [queryParams]="row.queryParams ?? null"
            >
              @if (row.icon) {
                <span class="gl-work-queue__icon" aria-hidden="true"><i class="pi" [class]="row.icon"></i></span>
              }
              <span class="gl-work-queue__label">{{ row.label }}</span>
              <span class="gl-work-queue__count">{{ row.count }}</span>
              <i class="pi pi-angle-right gl-work-queue__go" aria-hidden="true"></i>
            </a>
          </li>
        }
      </ul>
    }
  `,
  styles: [
    `
      :host {
        display: block;
      }

      .gl-work-queue {
        display: flex;
        flex-direction: column;
        gap: var(--gl-space-1);
        margin: 0;
        padding: 0;
        list-style: none;
      }

      .gl-work-queue__link {
        display: flex;
        align-items: center;
        gap: var(--gl-space-3);
        padding: var(--gl-space-3) var(--gl-space-4);
        border: 1px solid var(--gl-color-border);
        border-radius: var(--gl-radius);
        background: var(--gl-color-bg);
        color: var(--gl-color-text);
        text-decoration: none;
      }

      .gl-work-queue__link:hover {
        border-color: var(--gl-color-border-strong);
        box-shadow: var(--gl-shadow-card);
      }

      .gl-work-queue__link:focus-visible {
        outline: var(--gl-focus-ring-width) solid var(--gl-focus-ring-color);
        outline-offset: var(--gl-focus-ring-offset);
      }

      .gl-work-queue__icon {
        display: inline-flex;
        align-items: center;
        justify-content: center;
        width: 1.75rem;
        height: 1.75rem;
        border-radius: var(--gl-radius);
        background: var(--gl-color-neutral-bg);
        color: var(--gl-color-neutral-fg);
        flex: none;
      }

      /* Grows to push the count and chevron to the far edge, whichever edge that is in this
         direction -- no physical left/right anywhere. */
      .gl-work-queue__label {
        flex: 1 1 auto;
        min-width: 0;
        font-weight: var(--gl-font-weight-medium);
      }

      .gl-work-queue__count {
        font-weight: var(--gl-font-weight-bold);
        font-variant-numeric: tabular-nums;
        flex: none;
      }

      .gl-work-queue__go {
        color: var(--gl-color-text-subtle);
        flex: none;
      }

      /* The chevron points the way the reader is going. */
      :host-context([dir='rtl']) .gl-work-queue__go {
        transform: scaleX(-1);
      }

      .gl-work-queue__link--warning .gl-work-queue__icon {
        background: var(--gl-color-warning-bg);
        color: var(--gl-color-warning-fg);
      }

      .gl-work-queue__link--danger .gl-work-queue__icon {
        background: var(--gl-color-danger-bg);
        color: var(--gl-color-danger-fg);
      }

      .gl-work-queue__link--primary .gl-work-queue__icon {
        background: var(--gl-color-primary-light);
        color: var(--gl-color-primary);
      }

      .gl-work-queue__link--success .gl-work-queue__icon {
        background: var(--gl-color-success-bg);
        color: var(--gl-color-success-fg);
      }
    `,
  ],
})
export class WorkQueueListComponent {
  readonly rows = input.required<readonly WorkQueueRow[]>();
  readonly ariaLabel = input<string>('Work waiting');
}
