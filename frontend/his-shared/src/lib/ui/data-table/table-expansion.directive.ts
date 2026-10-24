import { Directive, TemplateRef, inject } from '@angular/core';

/**
 * Marks an `<ng-template>` passed as content into `gl-data-table` as the expanded-row detail, shown
 * under a row when the table's own chevron toggle opens it -- e.g.
 *   <gl-data-table [expandable]="true" ...>
 *     <ng-template glExpansion let-row>
 *       <div class="order-lines">...</div>
 *     </ng-template>
 *   </gl-data-table>
 * Only one is expected per table; `[expandable]` is ignored if none is supplied.
 */
@Directive({
  selector: 'ng-template[glExpansion]',
})
export class DataTableExpansionDirective {
  readonly templateRef = inject(TemplateRef<unknown>);
}
