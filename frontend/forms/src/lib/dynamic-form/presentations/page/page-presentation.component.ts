import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, type TemplateRef, input } from '@angular/core';

/** The lightest-chrome presentation: a titled block, no overlay/modal mechanics -- for a form that is the whole page. */
@Component({
  selector: 'pf-page-presentation',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [NgTemplateOutlet],
  template: `
    <div class="pf-page-presentation">
      @if (title()) {
        <h1 class="pf-page-presentation__title">{{ title() }}</h1>
      }
      <ng-container [ngTemplateOutlet]="bodyTemplate()" />
    </div>
  `,
  styleUrl: './page-presentation.component.scss',
})
export class PagePresentationComponent {
  readonly title = input<string>('');
  readonly bodyTemplate = input.required<TemplateRef<unknown>>();
}
