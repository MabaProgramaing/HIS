import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, type TemplateRef, input } from '@angular/core';

/** No chrome at all -- for a form embedded directly inside a larger page section. */
@Component({
  selector: 'pf-inline-presentation',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [NgTemplateOutlet],
  template: `<ng-container [ngTemplateOutlet]="bodyTemplate()" />`,
})
export class InlinePresentationComponent {
  readonly bodyTemplate = input.required<TemplateRef<unknown>>();
}
