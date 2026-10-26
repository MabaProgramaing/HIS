import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, type TemplateRef, input, output } from '@angular/core';
import { DialogModule } from 'primeng/dialog';

/**
 * Takes its body as a `TemplateRef`, not `<ng-content>` -- `PresentationHostComponent` switches
 * between 4 of these, and Angular only honours ONE unselected `<ng-content>` across sibling
 * conditional branches (confirmed by a real test failure), so the host captures its projected
 * content into a single `<ng-template>` once and hands the reference down instead.
 */
@Component({
  selector: 'pf-dialog-presentation',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DialogModule, NgTemplateOutlet],
  template: `
    <p-dialog [visible]="visible()" [modal]="true" [header]="title()" [style]="{ width: 'min(48rem, 95vw)' }" (visibleChange)="visibleChange.emit($event)">
      <ng-container [ngTemplateOutlet]="bodyTemplate()" />
    </p-dialog>
  `,
})
export class DialogPresentationComponent {
  readonly visible = input(false);
  readonly title = input<string>('');
  readonly bodyTemplate = input.required<TemplateRef<unknown>>();
  readonly visibleChange = output<boolean>();
}
