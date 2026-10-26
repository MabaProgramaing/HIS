import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, type TemplateRef, input, output } from '@angular/core';
import { DrawerModule } from 'primeng/drawer';

@Component({
  selector: 'pf-drawer-presentation',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DrawerModule, NgTemplateOutlet],
  template: `
    <p-drawer [visible]="visible()" position="right" [header]="title()" [style]="{ width: 'min(32rem, 95vw)' }" (visibleChange)="visibleChange.emit($event)">
      <ng-container [ngTemplateOutlet]="bodyTemplate()" />
    </p-drawer>
  `,
})
export class DrawerPresentationComponent {
  readonly visible = input(false);
  readonly title = input<string>('');
  readonly bodyTemplate = input.required<TemplateRef<unknown>>();
  readonly visibleChange = output<boolean>();
}
