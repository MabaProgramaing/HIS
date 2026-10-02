import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { InventoryEditSectionComponent } from './inventory-edit-section.component';

/**
 * One field that reads as text until its section is being edited, then becomes its real control.
 *
 * Why this exists rather than leaving every field as an input: a workspace tab is mostly a thing to
 * *read*. A grid of thirty focusable boxes is slower to scan than a definition list, and it invites
 * a stray keystroke into a field nobody meant to touch -- which in this domain is a storage
 * temperature or a controlled-substance schedule.
 *
 * It takes the edit state from the enclosing `his-inventory-edit-section` by injection rather than
 * a binding, so a page does not thread `[editing]` through every field. That lookup works because
 * the field is declared *inside* the section's tag, which puts the section's host element on the
 * field's injector chain. (Contrast the workspace shell, where the `p-tabs` sits inside the shell's
 * own template and projected panels therefore cannot reach it -- hence templates there.)
 *
 * The control itself is supplied by the page, marked `editor`, so this never second-guesses which
 * one is right. That matters: reference data must go through `gl-autocomplete`, which submits the
 * identifier rather than the typed text, and a bespoke input here would be an invitation to break
 * that rule.
 *
 *   <his-inventory-inline-edit label="Generic name" [display]="item.genericName">
 *     <gl-autocomplete editor formControlName="genericId" [suggestions]="matches()" />
 *   </his-inventory-inline-edit>
 */
@Component({
  selector: 'his-inventory-inline-edit',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="inventory-inline-edit" [class.inventory-inline-edit--editing]="editing()">
      @if (editing()) {
        <ng-content select="[editor]" />
      } @else {
        <span class="inventory-inline-edit__label">{{ label() }}</span>
        <span class="inventory-inline-edit__value" [class.inventory-inline-edit__value--empty]="isEmpty()">
          {{ isEmpty() ? emptyText() : display() }}
        </span>
      }
    </div>
  `,
  styleUrl: './inventory-inline-edit.component.scss',
})
export class InventoryInlineEditComponent {
  private readonly section = inject(InventoryEditSectionComponent, { optional: true });

  readonly label = input.required<string>();

  /**
   * What to show when not editing. A *display* value: for reference data this is the localized
   * label, while the control behind it submits the identifier.
   */
  readonly display = input<string | number | null | undefined>(null);

  /** Shown instead of an empty value, so a blank row still reads as a row. */
  readonly emptyText = input('—');

  /** Forces edit mode for a field used outside a section; otherwise the section decides. */
  readonly forceEditing = input<boolean | null>(null);

  protected readonly editing = computed<boolean>(() => this.forceEditing() ?? this.section?.editing() ?? false);

  protected readonly isEmpty = computed<boolean>(() => {
    const value = this.display();
    return value === null || value === undefined || value === '';
  });
}
