import { Directive, TemplateRef, inject } from '@angular/core';

/**
 * Marks an `<ng-template>` passed as content into `gl-data-table` as the body of the Filters panel
 * that opens from the toolbar's Filters button -- e.g.
 *   <gl-data-table [showFiltersButton]="true" [activeFilterSummary]="chips()" (clearFilters)="..." ...>
 *     <ng-template glFilters>
 *       <gl-select [options]="statuses" ... />
 *     </ng-template>
 *   </gl-data-table>
 * The table owns the open/close chrome and the active-filter chip bar; the host owns the actual
 * filter controls and how they translate into a reload, same as it always has.
 */
@Directive({
  selector: 'ng-template[glFilters]',
})
export class DataTableFiltersDirective {
  readonly templateRef = inject(TemplateRef<unknown>);
}
