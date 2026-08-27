import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { DatePipe } from '@angular/common';
import { LogoComponent } from '../logo/logo.component';

/**
 * Thin print-layout wrapper: a masthead (GreenLand HIS mark + document title) and a
 * "Generated at" timestamp, wrapping arbitrary projected content for the document body.
 *
 * Deliberately not a rigid one-size-fits-all template -- Purchase Order, Goods Receipt, and Cycle
 * Count print views each have a different content shape (different meta fields, different table
 * columns), so this only supplies the masthead/footer chrome shared across all three and leaves
 * the body to `<ng-content>`.
 *
 * Consumers render this inside a `.print-only` container (see the shared print.scss) so it's
 * inert on screen and only appears when the browser's native print dialog is invoked via
 * `window.print()` -- no PDF-generation library involved, per this phase's approved design choice.
 */
@Component({
  selector: 'gl-printable-document',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, LogoComponent],
  template: `
    <div class="gl-printable">
      <header class="gl-printable__masthead">
        <gl-logo [size]="32" [showWordmark]="true" />
        <div class="gl-printable__title-block">
          <h1 class="gl-printable__title">{{ title() }}</h1>
          @if (subtitle()) {
            <p class="gl-printable__subtitle">{{ subtitle() }}</p>
          }
        </div>
      </header>

      <p class="gl-printable__generated">Generated at {{ now | date: 'medium' }}</p>

      <div class="gl-printable__body">
        <ng-content />
      </div>
    </div>
  `,
  styleUrl: './printable-document.component.scss',
})
export class PrintableDocumentComponent {
  readonly title = input.required<string>();
  readonly subtitle = input<string | null>(null);

  protected readonly now = new Date();
}
