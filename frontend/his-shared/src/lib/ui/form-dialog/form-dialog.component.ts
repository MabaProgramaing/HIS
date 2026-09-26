import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { DialogModule } from 'primeng/dialog';
import { ButtonComponent } from '../button/button.component';

/**
 * The "few fields -> dialog" half of the create/edit pattern: a small, self-contained modal for a
 * form with a handful of plain fields, used instead of navigating to a whole new route. Anything
 * with nested line-items, multi-section tabs, or effective-dating sub-flows stays a full page --
 * this component is deliberately not trying to host that complexity.
 *
 * Usage: put the form fields as content; the component owns the header chrome, footer
 * Cancel/Save buttons, and the width the dialog opens at.
 *
 *   <gl-form-dialog [(visible)]="showCreate" header="New Cost Center" [saveDisabled]="form.invalid"
 *                    [saving]="creating()" (save)="onSave()" (cancelled)="showCreate.set(false)">
 *     <gl-input label="Code" ... />
 *     ...
 *   </gl-form-dialog>
 */
@Component({
  selector: 'gl-form-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DialogModule, ButtonComponent],
  template: `
    <p-dialog
      [visible]="visible()"
      (visibleChange)="onVisibleChange($event)"
      [header]="header()"
      [modal]="true"
      [dismissableMask]="!saving()"
      [closable]="!saving()"
      [style]="{ width: width() }"
      [breakpoints]="{ '640px': '92vw' }"
    >
      <div class="gl-form-dialog__body">
        <ng-content />
      </div>
      <ng-template #footer>
        <div class="gl-form-dialog__footer">
          <gl-button variant="secondary" [disabled]="saving()" (pressed)="onCancel()">{{ cancelLabel() }}</gl-button>
          <gl-button [loading]="saving()" [disabled]="saveDisabled()" (pressed)="save.emit()">{{ saveLabel() }}</gl-button>
        </div>
      </ng-template>
    </p-dialog>
  `,
  styleUrl: './form-dialog.component.scss',
})
export class FormDialogComponent {
  readonly visible = input(false);
  readonly header = input('');
  readonly width = input('32rem');
  readonly saving = input(false);
  readonly saveDisabled = input(false);
  readonly saveLabel = input('Save');
  readonly cancelLabel = input('Cancel');

  readonly visibleChange = output<boolean>();
  readonly save = output<void>();
  readonly cancelled = output<void>();

  protected onVisibleChange(value: boolean): void {
    this.visibleChange.emit(value);
    if (!value) {
      this.cancelled.emit();
    }
  }

  protected onCancel(): void {
    this.visibleChange.emit(false);
    this.cancelled.emit();
  }
}
