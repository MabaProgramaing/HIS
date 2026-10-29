import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, type TemplateRef, input } from '@angular/core';

/**
 * A responsive grid wrapping whatever a caller's template projects per item -- knows nothing about
 * fields, forms, or the engine (architecture: `layout` owns "responsive grid and visual grouping",
 * not "data tree semantics"). `dynamic-form`'s engine uses this for its own field list; a future
 * `sections` feature would use the same component for a different item shape.
 */
@Component({
  selector: 'pf-dynamic-form-grid',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [NgTemplateOutlet],
  template: `
    <div class="pf-dynamic-form-grid">
      @for (item of items(); track item.key) {
        <div
          class="pf-dynamic-form-grid__cell"
          [class.pf-dynamic-form-grid__cell--flow]="!item.colSpan"
          [style.grid-column]="item.colSpan ? 'span ' + item.colSpan : null"
        >
          <ng-container [ngTemplateOutlet]="cellTemplate()" [ngTemplateOutletContext]="{ $implicit: item }" />
        </div>
      }
    </div>
  `,
  styleUrl: './dynamic-form-grid.component.scss',
})
export class DynamicFormGridComponent<T extends { key: string; colSpan: number | null }> {
  readonly items = input.required<readonly T[]>();
  readonly cellTemplate = input.required<TemplateRef<{ $implicit: T }>>();
}
