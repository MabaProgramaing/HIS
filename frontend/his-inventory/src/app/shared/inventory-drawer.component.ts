import { ChangeDetectionStrategy, Component, inject, input, model, output } from '@angular/core';
import { DrawerModule } from 'primeng/drawer';
import { DirectionService } from '@greenland/his-shared';

/**
 * The slide-over panel every Inventory screen should use for contextual work -- adjusting stock,
 * peeking at an item -- instead of a modal dialog.
 *
 * Why a shared wrapper rather than `p-drawer` per page: the same reasoning that produced
 * `inventory-page.component.ts`. There are ~27 files using dialogs today, and if each reached for
 * `p-drawer` directly they would each pick their own width, decide separately whether Escape should
 * close mid-edit, and get RTL right or wrong independently. Centralising it means those decisions
 * are made once, here.
 *
 * Two behaviours are deliberate and worth knowing about:
 *
 * - **Direction-aware side.** A drawer belongs on the trailing edge of the reading direction, so it
 *   opens from the right in English and from the left in Arabic. `p-drawer` takes physical
 *   'left'/'right', so the logical `end`/`start` is resolved here against `DirectionService` rather
 *   than hardcoded per page.
 * - **Dismissal can be blocked.** `busy` disables the close affordances while a submit is in
 *   flight. The forms these will host post with idempotency keys, and a panel that vanishes
 *   mid-request invites the user to do it again.
 */
@Component({
  selector: 'his-inventory-drawer',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DrawerModule],
  template: `
    <p-drawer
      [(visible)]="visible"
      [position]="resolvedPosition()"
      [header]="header()"
      [style]="{ width: width() }"
      [modal]="true"
      [dismissible]="!busy()"
      [closeOnEscape]="!busy()"
      [closable]="!busy()"
      styleClass="inventory-drawer"
      (onHide)="closed.emit()"
    >
      <div class="inventory-drawer__body">
        <ng-content />
      </div>

      <ng-template #footer>
        <div class="inventory-drawer__footer">
          <ng-content select="[footer]" />
        </div>
      </ng-template>
    </p-drawer>
  `,
  styleUrl: './inventory-drawer.component.scss',
})
export class InventoryDrawerComponent {
  private readonly direction = inject(DirectionService);

  /** Two-way, so a page can drive this from a signal without wiring an event by hand. */
  readonly visible = model(false);

  readonly header = input('');

  /**
   * Which edge to enter from, in logical terms. `end` (the default) is the trailing edge: right in
   * English, left in Arabic.
   */
  readonly side = input<'start' | 'end'>('end');

  /** Wide enough for a form, capped so it never becomes a full-screen takeover on a large monitor. */
  readonly width = input('min(32rem, 100vw)');

  /** While true the drawer cannot be dismissed -- see the note about in-flight submits above. */
  readonly busy = input(false);

  readonly closed = output<void>();

  protected resolvedPosition(): 'left' | 'right' {
    const isRtl = this.direction.direction() === 'rtl';
    return this.side() === 'end' ? (isRtl ? 'left' : 'right') : isRtl ? 'right' : 'left';
  }
}
