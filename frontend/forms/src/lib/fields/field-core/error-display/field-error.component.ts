import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/** The error text markup every field shows the same way -- centralised so it never drifts field to field. */
@Component({
  selector: 'pf-field-error',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (message()) {
      <span [id]="errorId()" class="pf-field-error" role="alert">{{ message() }}</span>
    }
  `,
  styleUrl: './field-error.component.scss',
})
export class FieldErrorComponent {
  readonly message = input<string | null>(null);
  readonly errorId = input<string | undefined>(undefined);
}
