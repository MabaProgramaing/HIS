import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/**
 * The standard clinical section container: a titled, bordered panel with an optional count and a
 * right-aligned actions slot (spec §4). Replaces the ad-hoc `<section><h2>` blocks that each chart
 * tab used to hand-roll, so section chrome is identical across the whole chart.
 */
@Component({
  selector: 'his-emr-section',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="gl-section" [class.gl-section--flush]="flush()">
      <header class="gl-section__header">
        <div class="gl-section__heading">
          @if (icon()) {
            <span class="gl-section__icon" aria-hidden="true"><i class="pi {{ icon() }}"></i></span>
          }
          <h2>{{ heading() }}</h2>
          @if (count() !== null) {
            <span class="gl-section__count">{{ count() }}</span>
          }
          @if (subtitle()) {
            <span class="gl-section__subtitle">{{ subtitle() }}</span>
          }
        </div>
        <div class="gl-section__actions">
          <ng-content select="[section-actions]" />
        </div>
      </header>
      <div class="gl-section__body">
        <ng-content />
      </div>
    </section>
  `,
})
export class SectionCardComponent {
  readonly heading = input.required<string>();
  /** Optional PrimeIcons name, drawn in the Figma panel's round badge before the heading. */
  readonly icon = input<string | null>(null);
  readonly subtitle = input<string | null>(null);
  readonly count = input<number | null>(null);
  /** Removes the body padding so a full-bleed table can sit flush inside the card. */
  readonly flush = input(false);
}
