import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { AppShellLayoutComponent } from '@greenland/his-shared';
import { InventoryNavComponent } from './inventory-nav.component';

/**
 * The page frame every Inventory screen sits in: app shell, sidebar nav, the page wrapper, and a
 * header with a title, an optional subtitle and a slot for actions.
 *
 * This exists because there was no shared layout at all. Each page hand-rolled the same shell
 * markup and re-declared the same SCSS mixin includes, which meant they drifted -- and the pages
 * that never got a stylesheet at all (requisitions and RFQs had none) rendered as full-bleed
 * unstyled tables with no way to notice short of opening them. A component cannot be forgotten the
 * way a stylesheet import can.
 *
 * Usage:
 *
 *   <his-inventory-page [title]="'nav.requisitions' | translate" [subtitle]="...">
 *     <ng-container actions><p-button ... /></ng-container>
 *     ...page content...
 *   </his-inventory-page>
 */
@Component({
  selector: 'his-inventory-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, InventoryNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="inventory-page">
        <header class="inventory-page__header">
          <div class="inventory-page__heading">
            <h1>{{ title() }}</h1>
            @if (subtitle()) {
              <p class="inventory-page__subtitle">{{ subtitle() }}</p>
            }
          </div>

          <div class="inventory-page__actions">
            <ng-content select="[actions]" />
          </div>
        </header>

        <ng-content />
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './inventory-page.component.scss',
})
export class InventoryPageComponent {
  readonly title = input.required<string>();

  /** One line saying what the screen is for. Omitted where the title already says it. */
  readonly subtitle = input<string | undefined>(undefined);
}
