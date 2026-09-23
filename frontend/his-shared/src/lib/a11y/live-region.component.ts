import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/**
 * A region that announces its own text when it changes (HIS-130).
 *
 * <p>
 * Generalised from the one working example in the repo: the handheld scan frame's accept/reject
 * echo (<code>his-pharmacy/src/app/handheld/scan-frame.component.ts</code>), which wraps its message
 * in <code>role="status" aria-live="polite"</code>. That was the only live region in either library.
 * </p>
 *
 * <p>
 * <b>Why a component rather than a directive.</b> The element has to exist and be in the accessibility
 * tree <em>before</em> the text lands in it, or the change is never announced &mdash; a region created
 * and populated in the same change-detection pass reads as initial content, not as an update. A
 * component that renders an always-present wrapper and swaps only the text inside gets that right by
 * construction; a directive on a block the page conditionally creates gets it wrong, which is the
 * mistake this exists to stop the next person making.
 * </p>
 *
 * <p>
 * For the same reason, <code>visuallyHidden</code> hides the region with CSS rather than
 * <code>&#64;if</code>: <code>display: none</code> and removal from the DOM both take it out of the
 * accessibility tree.
 * </p>
 *
 * @example
 * <gl-live-region [message]="boardSummary()" />
 */
@Component({
  selector: 'gl-live-region',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div
      [attr.role]="politeness() === 'assertive' ? 'alert' : 'status'"
      [attr.aria-live]="politeness()"
      aria-atomic="true"
      [class.gl-live-region--hidden]="visuallyHidden()"
    >
      {{ message() }}
    </div>
  `,
  styles: `
    /* Off screen but still in the accessibility tree -- display:none would silence it. */
    .gl-live-region--hidden {
      position: absolute;
      width: 1px;
      height: 1px;
      margin: -1px;
      padding: 0;
      overflow: hidden;
      clip-path: inset(50%);
      white-space: nowrap;
      border: 0;
    }
  `,
})
export class GlLiveRegionComponent {
  /** The sentence to read. Changing it is what announces; an empty string reads nothing. */
  readonly message = input<string | null>('');

  /** `assertive` interrupts. Reserve it for what must not be missed. */
  readonly politeness = input<'polite' | 'assertive'>('polite');

  /** True when the text is for screen readers only and the page shows the change some other way. */
  readonly visuallyHidden = input(true);
}
