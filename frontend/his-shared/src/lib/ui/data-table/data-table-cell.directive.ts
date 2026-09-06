import { Directive, TemplateRef, inject, input } from '@angular/core';

/**
 * Marks an `<ng-template>` passed as content into `gl-data-table` as the custom renderer for one
 * column, keyed by `DataTableColumn.key` -- e.g.
 *   <gl-data-table [columns]="columns" ...>
 *     <ng-template glCell="status" let-row>
 *       <span class="badge" [class]="'badge--' + badgeTone(row.status)">{{ row.statusLabel }}</span>
 *     </ng-template>
 *   </gl-data-table>
 * Exists because `DataTableColumn.cell` only produces a plain string via text interpolation --
 * this is the escape hatch for a column that needs to render an element (a badge, a router link,
 * an action button), not just formatted text.
 */
@Directive({
  selector: 'ng-template[glCell]',
})
export class DataTableCellDirective {
  readonly glCell = input.required<string>();
  readonly templateRef = inject(TemplateRef<unknown>);
}
