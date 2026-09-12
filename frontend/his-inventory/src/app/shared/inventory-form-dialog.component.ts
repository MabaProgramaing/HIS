import { ChangeDetectionStrategy, Component, input, model, output } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { MessageModule } from 'primeng/message';

/**
 * The shared shape for a dialog that holds a form.
 *
 * Inventory has 46 dialogs at **ten different widths** -- 24, 26, 28, 30, 32, 34, 36, 46, 56 and
 * 60rem. Nobody decided that; each one was sized by whoever wrote it. The clustering between 26 and
 * 36rem is not meaningful variation, it is drift, and it means two dialogs opened one after another
 * jump around the screen for no reason the person can perceive.
 *
 * So there are two sizes and the choice is about content, not taste:
 *
 * - `standard` (32rem) -- a stack of fields. Roughly 34 of the 46.
 * - `wide` (60rem) -- contains a table, a side-by-side comparison, or a wizard step.
 *
 * Anything that fits neither should stay bespoke and say why in a comment.
 *
 * A tall form scrolls inside the dialog rather than growing past the viewport, and the footer
 * scrolls with it -- it is inside the form so that pressing Enter in a field still submits.
 *
 * The footer is fixed in the same order as the form pages: cancel on the leading edge, primary on
 * the trailing edge. Save failures surface inside the dialog rather than as a toast behind it --
 * a toast fires while the dialog still covers the screen, and can be gone before it is closed.
 */
@Component({
  selector: 'his-inventory-form-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DialogModule, ButtonModule, MessageModule, TranslatePipe],
  template: `
    <p-dialog
      [visible]="visible()"
      (visibleChange)="onVisibleChange($event)"
      [modal]="true"
      [draggable]="false"
      [dismissableMask]="!saving()"
      [closable]="!saving()"
      [style]="{ width: size() === 'wide' ? '60rem' : '32rem', 'max-height': '90vh' }"
      [contentStyle]="{ 'overflow-y': 'auto' }"
      [header]="header()"
    >
      <form class="inventory-form-dialog__body" (ngSubmit)="submitted.emit()">
        <ng-content />

        @if (error()) {
          <p-message severity="error" [closable]="false">{{ error() }}</p-message>
        }

        <div class="inventory-dialog-actions">
          <p-button
            type="button"
            severity="secondary"
            [text]="true"
            [disabled]="saving()"
            [label]="cancelLabel() || ((readonly() ? 'common.close' : 'common.cancel') | translate)"
            (onClick)="close()"
          />

          <ng-content select="[secondary-actions]" />

          @if (!readonly()) {
            <p-button
              type="submit"
              [loading]="saving()"
              [disabled]="submitDisabled()"
              [label]="submitLabel() || ('common.save' | translate)"
            />
          }
        </div>
      </form>
    </p-dialog>
  `,
  styles: `
    .inventory-form-dialog__body {
      display: flex;
      flex-direction: column;
      gap: var(--gl-space-4);
    }
  `,
})
export class InventoryFormDialogComponent {
  /** Two-way, so a page can close the dialog by writing to the same signal it opened it with. */
  readonly visible = model(false);

  readonly header = input('');

  /** `standard` for a stack of fields, `wide` only for a table, comparison or wizard step. */
  readonly size = input<'standard' | 'wide'>('standard');

  readonly submitLabel = input<string | undefined>(undefined);

  readonly cancelLabel = input<string | undefined>(undefined);

  readonly saving = input(false);

  readonly submitDisabled = input(false);

  /** A view, not a form: no primary button, and the one button left says "Close". */
  readonly readonly = input(false);

  /** A save failure, shown inside the dialog where the person is still looking. */
  readonly error = input<string | null>(null);

  readonly submitted = output<void>();

  readonly cancelled = output<void>();

  protected close(): void {
    this.visible.set(false);
    this.cancelled.emit();
  }

  protected onVisibleChange(visible: boolean): void {
    // A save in flight must not be dismissable: the record is mid-write and closing the dialog would
    // leave the person with no way to see whether it succeeded.
    if (!visible && this.saving()) {
      return;
    }

    this.visible.set(visible);

    if (!visible) {
      this.cancelled.emit();
    }
  }
}
