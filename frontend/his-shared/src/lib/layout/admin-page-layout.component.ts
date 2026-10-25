import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { DensityService } from '../services/theme/density.service';

/**
 * Shared chrome for every admin screen -- title + a link back up one level, so none of them
 * re-implement the same header.
 *
 * <p>
 * It injects `DensityService` for its side effect rather than for anything it reads. The service
 * writes `data-density` onto the document in an `effect()`, and an `effect()` in a service that is
 * never injected never runs -- so on these screens the attribute was simply absent and every table,
 * card and control sat at the comfortable defaults no matter what the user had chosen. Only the app
 * shell layout and inventory's page wrapper were constructing it, and the admin pages use neither.
 * </p>
 */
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

      <div class="gl-admin-page__content" [class.gl-admin-page__content--full]="fullWidth()">
        <ng-content />
      </div>
    </div>
  `,
  styleUrl: './admin-page-layout.component.scss',
})
export class AdminPageLayoutComponent {
  constructor() {
    // Constructed for its effect, which applies data-density to the document. Nothing is read from
    // it, so it is not bound to a field -- an unused private member fails the build.
    inject(DensityService);
  }

  readonly title = input.required<string>();
  readonly backLink = input<string>('/admin');
  readonly backLabel = input<string>('Back to admin');
  /** For a page whose content is a wide data table rather than a form -- see the `--full` modifier in the stylesheet. */
  readonly fullWidth = input(false);
}
