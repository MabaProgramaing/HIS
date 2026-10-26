import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { FieldErrorComponent } from '../error-display/field-error.component';

/**
 * The label + control-slot + error markup every field shares -- a concrete field projects its own
 * PrimeNG control through `<ng-content>` and otherwise never touches this layout. Exists so a new
 * field type can't drift from the established label/required-mark/error layout just by being
 * written by hand.
 */
@Component({
  selector: 'pf-field-shell',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FieldErrorComponent],
  template: `
    <div class="pf-field-shell">
      @if (label()) {
        <label [for]="controlId()" class="pf-field-shell__label">
          {{ label() }}
          @if (required()) {
            <span class="pf-field-shell__required" aria-hidden="true">*</span>
          }
        </label>
      }
      <ng-content />
      <pf-field-error [message]="errorMessage()" [errorId]="errorId()" />
    </div>
  `,
  styleUrl: './field-shell.component.scss',
})
export class FieldShellComponent {
  readonly controlId = input.required<string>();
  readonly label = input<string>('');
  readonly required = input(false);
  readonly errorMessage = input<string | null>(null);
  readonly errorId = input<string | undefined>(undefined);
}
