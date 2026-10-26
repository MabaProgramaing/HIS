import { ChangeDetectionStrategy, Component, type TemplateRef, input, output, viewChild } from '@angular/core';
import type { FormPresentation } from '../../../contracts/presentation';
import { DialogPresentationComponent } from '../dialog/dialog-presentation.component';
import { DrawerPresentationComponent } from '../drawer/drawer-presentation.component';
import { InlinePresentationComponent } from '../inline/inline-presentation.component';
import { PagePresentationComponent } from '../page/page-presentation.component';

/**
 * Picks the one presentation adapter a form's own content gets rendered into. A caller never
 * imports a presentation component directly -- it picks `presentation` and projects its
 * `<pf-dynamic-form>` through here, so switching a form from a page to a dialog is a one-input
 * change, not a template rewrite.
 *
 * Captures its projected content into a single `<ng-template>` and hands that `TemplateRef` to
 * whichever presentation is active, rather than giving each `@switch` branch its own
 * `<ng-content>` -- Angular only honours ONE unselected `<ng-content>` across sibling conditional
 * branches (confirmed by a real test failure while building this), so 4 separate `<ng-content>`s
 * silently only project into the last one.
 */
@Component({
  selector: 'pf-presentation-host',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DialogPresentationComponent, DrawerPresentationComponent, PagePresentationComponent, InlinePresentationComponent],
  template: `
    <ng-template #body><ng-content /></ng-template>
    @switch (presentation()) {
      @case ('dialog') {
        <pf-dialog-presentation [visible]="visible()" [title]="title()" [bodyTemplate]="bodyTemplate()" (visibleChange)="visibleChange.emit($event)" />
      }
      @case ('drawer') {
        <pf-drawer-presentation [visible]="visible()" [title]="title()" [bodyTemplate]="bodyTemplate()" (visibleChange)="visibleChange.emit($event)" />
      }
      @case ('inline') {
        <pf-inline-presentation [bodyTemplate]="bodyTemplate()" />
      }
      @default {
        <pf-page-presentation [title]="title()" [bodyTemplate]="bodyTemplate()" />
      }
    }
  `,
})
export class PresentationHostComponent {
  readonly presentation = input<FormPresentation>('page');
  readonly visible = input(false);
  readonly title = input<string>('');
  readonly visibleChange = output<boolean>();

  protected readonly bodyTemplate = viewChild.required<TemplateRef<unknown>>('body');
}
