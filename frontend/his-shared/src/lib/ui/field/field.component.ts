import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/**
 * A label above a control, a placeholder inside it, and one line underneath for the hint or the
 * error. The control itself is projected, so this never second-guesses which one is right.
 *
 * <p>
 * This exists because the suite had the tokens for a field but no single place that used them.
 * `--gl-field-label-size`, `--gl-field-label-weight` and `--gl-field-label-gap` were declared in
 * `tokens.scss` and consumed by `gl-input` and eight `his-emr` pages -- and by nothing at all in
 * inventory or pharmacy, which between them hand-rolled the same markup about seven hundred times:
 * one `.inventory-field` global that hardcoded its own 0.375rem label gap and weight 600, and
 * forty-five separate per-page `*__field` classes in pharmacy, three of which disagreed about the
 * gap. The result was a label that sat a different distance above its control depending on which
 * screen you were on, and a density toggle that could not move any of them.
 * </p>
 *
 * <p>
 * Two details here are load-bearing rather than stylistic. The first is that the error
 * <i>replaces</i> the hint rather than stacking under it, so a field does not grow taller the
 * moment it goes invalid and shove the rest of the form down the page -- copied from
 * `gl-autocomplete`, which got this right first. The second is in the stylesheet: the wrapper is a
 * wrapping flex <i>row</i> whose children are forced to full width, not a flex column. As a column
 * the required asterisk becomes its own flex item and lands on a line of its own underneath the
 * label text, which is a bug `.inventory-field` already had to fix once across 342 fields. Do not
 * "simplify" it.
 * </p>
 *
 * <p>
 * The placeholder belongs on the projected control, because a component cannot set an attribute on
 * content it is given. That is deliberate rather than a limitation worked around: a placeholder
 * should be an example or a format (<code>e.g. Paracetamol 500mg</code>, <code>GTIN-13</code>),
 * which only the caller knows. A placeholder that merely restates its own label is noise that
 * vanishes on focus.
 * </p>
 *
 * <p>
 * <b>Reference data does not belong behind a bare input here.</b> A value that can be modelled as
 * master data, an enumeration, a boolean, a number with a unit, a date or a relation goes through
 * `gl-autocomplete` or a select, which submit the identifier and display the localized label. This
 * component makes a free-text box look well-dressed, which is exactly why it must not be used to
 * dress one that should have been a lookup.
 * </p>
 *
 *   <gl-field [label]="'items.form.nameEn' | translate" [required]="true" controlId="item-name">
 *     <input pInputText id="item-name" formControlName="name"
 *       [placeholder]="'items.form.nameEnPlaceholder' | translate" />
 *   </gl-field>
 */
@Component({
  selector: 'gl-field',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="gl-field">
      @if (label()) {
        <label class="gl-field__label" [attr.for]="controlId() || null">
          {{ label() }}
          @if (required()) {
            <span class="gl-field__required" aria-hidden="true">*</span>
          }
        </label>
      }
      <ng-content />
      @if (error()) {
        <span class="gl-field__error">{{ error() }}</span>
      } @else if (hint()) {
        <span class="gl-field__hint">{{ hint() }}</span>
      }
    </div>
  `,
  styleUrl: './field.component.scss',
})
export class FieldComponent {
  readonly label = input<string>('');

  /** Shown under the control until there is an error to show instead. */
  readonly hint = input<string | null>(null);

  /** A validation message for this one field. Takes the hint's place rather than stacking below it. */
  readonly error = input<string | null>(null);

  readonly required = input(false);

  /**
   * The projected control's own `id` (or a PrimeNG `inputId`), so the label is natively associated
   * with it and clicking the label focuses the control. Left empty the label still renders and still
   * reads correctly for a sighted user, but a screen reader will not tie the two together -- so set
   * it wherever the control can carry an id.
   */
  readonly controlId = input<string>('');
}
