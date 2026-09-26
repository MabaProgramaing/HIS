import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { SkeletonModule } from 'primeng/skeleton';

export type StatTileTone = 'neutral' | 'primary' | 'success' | 'warning' | 'danger';

/**
 * One number that opens the list behind it (HIS-061). A tile is a link, never a card with a
 * button: the count is the invitation, the route is the answer. `count` null renders a skeleton --
 * a tile shows nothing rather than a confident zero until its number has arrived. Tokens only, so
 * every app's tiles read the same and the dark theme (HIS-070) gets them for free.
 */
@Component({
  selector: 'gl-stat-tile',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [NgTemplateOutlet, RouterLink, SkeletonModule],
  template: `
    @if (route(); as route) {
      <a
        class="gl-stat-tile"
        [class]="toneClass()"
        [routerLink]="route"
        [queryParams]="queryParams()"
        [attr.aria-label]="ariaLabel()"
      >
        <ng-container *ngTemplateOutlet="body" />
      </a>
    } @else {
      <div class="gl-stat-tile" [class]="toneClass()" [attr.aria-label]="ariaLabel()">
        <ng-container *ngTemplateOutlet="body" />
      </div>
    }

    <ng-template #body>
      <span class="gl-stat-tile__label">
        @if (icon(); as icon) {
          <span class="gl-stat-tile__icon" aria-hidden="true"><i class="pi" [class]="icon"></i></span>
        }
        {{ label() }}
      </span>
      <span class="gl-stat-tile__value">
        @if (count() === null) {
          <p-skeleton width="3.5rem" height="2rem" />
        } @else {
          {{ count() }}
        }
      </span>
      @if (hint(); as hint) {
        <span class="gl-stat-tile__hint">{{ hint }}</span>
      }
    </ng-template>
  `,
  styles: [
    `
      :host {
        display: block;
        min-width: 0;
      }

      .gl-stat-tile {
        display: flex;
        flex-direction: column;
        gap: var(--gl-space-2);
        padding: var(--gl-space-4);
        border: 1px solid var(--gl-color-border);
        border-radius: var(--gl-radius-lg);
        background: var(--gl-color-surface);
        color: var(--gl-color-text);
        text-decoration: none;
        box-shadow: var(--gl-shadow-card);
        transition:
          box-shadow var(--gl-duration-fast) var(--gl-ease-standard),
          border-color var(--gl-duration-fast) var(--gl-ease-standard);
      }

      a.gl-stat-tile:hover {
        box-shadow: var(--gl-shadow-card-hover);
        border-color: var(--gl-color-border-strong);
      }

      a.gl-stat-tile:focus-visible {
        outline: var(--gl-focus-ring-width) solid var(--gl-focus-ring-color);
        outline-offset: var(--gl-focus-ring-offset);
      }

      .gl-stat-tile__label {
        display: flex;
        align-items: center;
        gap: var(--gl-space-2);
        font-size: var(--gl-font-size-sm);
        color: var(--gl-color-text-muted);
        font-weight: var(--gl-font-weight-medium);
      }

      .gl-stat-tile__icon {
        display: inline-flex;
        align-items: center;
        justify-content: center;
        width: 1.75rem;
        height: 1.75rem;
        border-radius: var(--gl-radius);
        background: var(--gl-color-neutral-bg);
        color: var(--gl-color-neutral-fg);
      }

      .gl-stat-tile__value {
        font-size: var(--gl-font-size-2xl);
        font-weight: var(--gl-font-weight-bold);
        line-height: var(--gl-line-height-tight);
        font-variant-numeric: tabular-nums;
      }

      .gl-stat-tile__hint {
        font-size: var(--gl-font-size-sm);
        color: var(--gl-color-text-subtle);
      }

      .gl-stat-tile--primary .gl-stat-tile__icon {
        background: var(--gl-color-primary-light);
        color: var(--gl-color-primary);
      }

      .gl-stat-tile--success .gl-stat-tile__icon {
        background: var(--gl-color-success-bg);
        color: var(--gl-color-success-fg);
      }

      .gl-stat-tile--warning .gl-stat-tile__icon {
        background: var(--gl-color-warning-bg);
        color: var(--gl-color-warning-fg);
      }

      .gl-stat-tile--danger .gl-stat-tile__icon {
        background: var(--gl-color-danger-bg);
        color: var(--gl-color-danger-fg);
      }

      .gl-stat-tile--danger.gl-stat-tile--alert {
        border-color: var(--gl-color-danger-border);
      }

      .gl-stat-tile--warning.gl-stat-tile--alert {
        border-color: var(--gl-color-warning-border);
      }
    `,
  ],
})
export class StatTileComponent {
  readonly label = input.required<string>();
  /** Null while loading: the tile shows a skeleton instead of a number it does not have. */
  readonly count = input<number | null>(null);
  readonly icon = input<string | null>(null);
  readonly tone = input<StatTileTone>('neutral');
  /** App-relative route the tile opens; a tile without one is static. */
  readonly route = input<string | null>(null);
  readonly queryParams = input<Record<string, string> | null>(null);
  readonly hint = input<string | null>(null);

  protected readonly toneClass = computed(() => {
    const classes = [`gl-stat-tile--${this.tone()}`];
    // A warning or danger tile with something in it is a call to action; an empty one is calm.
    if ((this.tone() === 'danger' || this.tone() === 'warning') && (this.count() ?? 0) > 0) {
      classes.push('gl-stat-tile--alert');
    }
    return classes.join(' ');
  });

  protected readonly ariaLabel = computed(() =>
    this.count() === null ? this.label() : `${this.label()}: ${this.count()}`,
  );
}
