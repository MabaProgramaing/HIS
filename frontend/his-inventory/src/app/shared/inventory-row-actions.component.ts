import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { MenuItem } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { MenuModule } from 'primeng/menu';

/**
 * The per-row actions control: one kebab that opens a menu, in place of a trailing strip of
 * buttons.
 *
 * Rows today carry a `(click)` on the `<tr>` itself *and* a visible button beside it, which leaves
 * two overlapping ways to act on one row and no way to tell which does what. Collapsing the
 * secondary actions into a menu leaves the row click meaning one thing -- open this record -- and
 * gives every other action a label instead of an icon the reader has to guess at.
 *
 * `appendTo="body"` is not optional here: every table in this module scrolls inside its own
 * `overflow-x: auto` container, and a popup rendered inside that container gets clipped at its
 * edge, which on the last column means the menu is simply invisible.
 */
@Component({
  selector: 'his-inventory-row-actions',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonModule, MenuModule],
  template: `
    <p-button
      type="button"
      severity="secondary"
      [text]="true"
      size="small"
      icon="pi pi-ellipsis-v"
      [ariaLabel]="label()"
      [disabled]="!items().length"
      (onClick)="menu.toggle($event)"
    />

    <p-menu #menu [model]="items()" [popup]="true" appendTo="body" />
  `,
})
export class InventoryRowActionsComponent {
  /** The actions for this row. An empty list disables the trigger rather than opening a blank menu. */
  readonly items = input.required<MenuItem[]>();

  /**
   * Accessible name for the trigger. Every row renders one of these, so "Actions" alone would leave
   * a screen-reader user with a list of identical buttons -- pass something that identifies the row.
   */
  readonly label = input('Actions');
}
