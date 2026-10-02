import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/**
 * The Al-Rahma (Mercy) Charitable Rehabilitation Hospital lockup: the heart-and-cross mark beside a
 * three-line wordmark (name, "(Mercy)", a sky-blue rule, the hospital's full name).
 *
 * The mark and the rule are the exact assets exported from the design file, served by the shell at
 * /brand/ -- every module is a separate SPA on the same origin, so one copy serves all of them,
 * printable documents included. `size` is the mark's height; the wordmark scales with it, so the
 * sidebar, the login page and a printed header use one component at three sizes.
 */
@Component({
  selector: 'gl-logo',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="gl-logo" [class.gl-logo--wordmark]="showWordmark()" [style.--gl-logo-scale]="scale()">
      <img
        class="gl-logo__mark"
        src="/brand/logo-mark.svg"
        alt=""
        [style.height.px]="size()"
        [style.width.px]="size() * markAspect"
      />

      @if (showWordmark()) {
        <span class="gl-logo__wordmark" [attr.aria-label]="name + ' (Mercy) ' + tagline">
          <span class="gl-logo__name" aria-hidden="true">{{ name }}</span>
          <span class="gl-logo__mercy" aria-hidden="true">(Mercy)</span>
          <img class="gl-logo__rule" src="/brand/logo-rule.svg" alt="" />
          <span class="gl-logo__tagline" aria-hidden="true">{{ tagline }}</span>
        </span>
      }
    </span>
  `,
  styleUrl: './logo.component.scss',
})
export class LogoComponent {
  /** Height of the mark in px. The design's lockup is drawn at 50. */
  readonly size = input(50);
  readonly showWordmark = input(true);

  protected readonly name = 'Al-Rahma';
  protected readonly tagline = 'Charitable Rehabilitation Hospital';

  /** The exported mark is 54.71 x 49.85. */
  protected readonly markAspect = 54.71 / 49.85;

  protected readonly scale = computed(() => this.size() / 50);
}
