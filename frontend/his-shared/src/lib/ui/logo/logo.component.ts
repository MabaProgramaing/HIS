import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/**
 * The GreenLand HIS mark -- a leaf (the "GreenLand" half) wrapped around a pulse line (the "HIS"
 * half), built as plain SVG shapes so no image asset or icon-font dependency is needed anywhere
 * it's used (login page, sidebar, favicon-adjacent contexts).
 */
@Component({
  selector: 'gl-logo',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="gl-logo" [class.gl-logo--wordmark]="showWordmark()">
      <svg class="gl-logo__mark" viewBox="0 0 40 40" [style.width.px]="size()" [style.height.px]="size()">
        <rect width="40" height="40" rx="10" fill="var(--gl-color-primary)" />
        <path
          d="M20 8c6 2.5 9 7 9 12.5S25.5 30.5 20 32c-6-2.5-9-7-9-11.5S14 10.5 20 8Z"
          fill="var(--gl-color-primary-hover)"
          opacity="0.55"
        />
        <path
          d="M12.5 21h4l2-4.5 2.5 8 2-4.5h4.5"
          fill="none"
          stroke="#ffffff"
          stroke-width="2"
          stroke-linecap="round"
          stroke-linejoin="round"
        />
      </svg>

      @if (showWordmark()) {
        <span class="gl-logo__wordmark">
          <span class="gl-logo__wordmark-primary">GreenLand</span>
          <span class="gl-logo__wordmark-secondary">HIS</span>
        </span>
      }
    </span>
  `,
  styleUrl: './logo.component.scss',
})
export class LogoComponent {
  readonly size = input(40);
  readonly showWordmark = input(true);
}
