import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';

/** Shared chrome for every admin screen -- title + a link back up one level, so none of them re-implement the same header. */
@Component({
  selector: 'gl-admin-page-layout',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink],
  template: `
    <div class="gl-admin-page">
      <header class="gl-admin-page__header">
        <h1>{{ title() }}</h1>
        <a class="gl-admin-page__back-link" [routerLink]="backLink()">{{ backLabel() }}</a>
      </header>

      <div class="gl-admin-page__content">
        <ng-content />
      </div>
    </div>
  `,
  styleUrl: './admin-page-layout.component.scss',
})
export class AdminPageLayoutComponent {
  readonly title = input.required<string>();
  readonly backLink = input<string>('/admin');
  readonly backLabel = input<string>('Back to admin');
}
