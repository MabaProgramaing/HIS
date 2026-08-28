import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

/**
 * Informative empty state (spec §73): states what is absent in clinical language and offers the
 * action that fills it, instead of leaving a blank table. "No records found" is never enough --
 * "no active allergies recorded" and "allergies not yet reviewed" mean different things.
 */
@Component({
  selector: 'his-emr-empty',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="gl-empty">
      <p class="gl-empty__message">{{ message() }}</p>
      @if (hint()) {
        <p class="gl-empty__hint">{{ hint() }}</p>
      }
      @if (actionLabel()) {
        <button type="button" class="gl-empty__action" (click)="action.emit()">{{ actionLabel() }}</button>
      }
    </div>
  `,
})
export class EmptyStateComponent {
  readonly message = input.required<string>();
  readonly hint = input<string | null>(null);
  readonly actionLabel = input<string | null>(null);

  readonly action = output<void>();
}
