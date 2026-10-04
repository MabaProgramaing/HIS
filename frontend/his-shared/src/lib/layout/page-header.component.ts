import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/**
 * The Figma page header: a soft round badge holding the page's icon, the title, a one-line subtitle,
 * and room on the far side for the page's own actions (project them with `gl-page-header-actions`).
 * One component so every page opens the same way instead of each restyling an <h1>.
 */
@Component({
  selector: 'gl-page-header',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <header class="gl-page-header">
      <span class="gl-page-header__icon" aria-hidden="true"><i class="pi {{ icon() }}"></i></span>
      <div class="gl-page-header__text">
        <h1 class="gl-page-header__title">{{ title() }}</h1>
        @if (subtitle()) {
          <p class="gl-page-header__subtitle">{{ subtitle() }}</p>
        }
      </div>
      <div class="gl-page-header__actions">
        <ng-content select="[gl-page-header-actions]" />
      </div>
    </header>
  `,
  styles: `
    :host {
      display: block;
    }

    .gl-page-header {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: var(--gl-space-3);
      font-family: var(--gl-font-family);
    }

    .gl-page-header__icon {
      display: inline-flex;
      flex: none;
      align-items: center;
      justify-content: center;
      width: 35px;
      height: 35px;
      border-radius: var(--gl-radius-full);
      background: var(--gl-color-primary-light);
      color: var(--gl-color-primary);
    }

    .gl-page-header__text {
      flex: 1;
      /* Narrow screens push the actions onto their own row rather than crushing the title. */
      min-width: min(16rem, 100%);
    }

    .gl-page-header__title {
      margin: 0;
      color: var(--gl-color-text);
      font-size: var(--gl-font-size-xl);
      font-weight: var(--gl-font-weight-bold);
    }

    .gl-page-header__subtitle {
      margin: var(--gl-space-1) 0 0;
      color: var(--gl-color-text-muted);
      font-size: var(--gl-font-size-sm);
    }

    .gl-page-header__actions {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: var(--gl-space-2);
    }

    @media (max-width: 640px) {
      .gl-page-header__title {
        font-size: var(--gl-font-size-lg);
      }

      .gl-page-header__actions {
        width: 100%;
      }
    }

    .gl-page-header__actions:empty {
      display: none;
    }
  `,
})
export class PageHeaderComponent {
  /** PrimeIcons name, e.g. 'pi-users'. */
  readonly icon = input.required<string>();
  readonly title = input.required<string>();
  readonly subtitle = input<string>('');
}
