import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { AppShellLayoutComponent } from '@greenland/his-shared';
import { InventoryNavComponent } from './inventory-nav.component';
import { DensityService } from './density.service';
import { ThemeService } from './theme.service';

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
 *
 * Detail and form pages render their own heading inside a data guard -- the title is the record's
 * number, which is not known until it loads -- so they pass `bare` and keep their header where it
 * is. They still get the frame, which is the part that was being copied.
 */
@Component({
  selector: 'his-inventory-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, InventoryNavComponent, ButtonModule, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <!-- no-print: the sidebar is navigation, and a printed page has nowhere to navigate to.
           Several pages print (receipts, count sheets, purchase orders) and each had set this
           itself; putting it here means a new printable page gets it without having to know. -->
      <div gl-sidebar-nav class="no-print">
        <his-inventory-nav />
      </div>

      <!-- Placed inside the shell but before the content: a keyboard user should not have to tab
           through the whole module nav on every page just to reach what they came for. -->
      <a class="skip-link" href="#inventory-main">{{ 'common.skipToContent' | translate }}</a>

      <div class="inventory-page" id="inventory-main" tabindex="-1">
        @if (!bare()) {
          <header class="inventory-page__header">
            <div class="inventory-page__heading">
              <h1>{{ title() }}</h1>
              @if (subtitle()) {
                <p class="inventory-page__subtitle">{{ subtitle() }}</p>
              }
            </div>

            <div class="inventory-page__actions">
              <ng-content select="[actions]" />

              <!-- Lives beside the page actions rather than above each table: a user sets their
                   density once and means it everywhere, and most pages have exactly one table. -->
              <p-button
                type="button"
                severity="secondary"
                [text]="true"
                size="small"
                [icon]="density.density() === 'compact' ? 'pi pi-bars' : 'pi pi-align-justify'"
                [ariaLabel]="
                  ('common.density' | translate) +
                  ': ' +
                  (density.density() === 'compact'
                    ? ('common.densityCompact' | translate)
                    : ('common.densityComfortable' | translate))
                "
                (onClick)="density.toggle()"
              />

              <!-- The dark palette existed in tokens.scss with nothing able to reach it. Sits beside
                   density because both are the same kind of thing: a viewing preference that belongs
                   to the person, not to the page. -->
              <p-button
                type="button"
                severity="secondary"
                [text]="true"
                size="small"
                [icon]="theme.resolved() === 'dark' ? 'pi pi-sun' : 'pi pi-moon'"
                [ariaLabel]="
                  ('common.theme' | translate) +
                  ': ' +
                  (theme.resolved() === 'dark' ? ('common.themeDark' | translate) : ('common.themeLight' | translate))
                "
                (onClick)="theme.toggle()"
              />
            </div>
          </header>
        }

        <ng-content />
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './inventory-page.component.scss',
})
export class InventoryPageComponent {
  /** Exposed to the template so the header can offer the row-density toggle. */
  protected readonly density = inject(DensityService);

  /** Exposed to the template so the header can offer the light/dark toggle. */
  protected readonly theme = inject(ThemeService);

  /** Not required: a `bare` page supplies its own heading from data that has yet to load. */
  readonly title = input<string>('');

  /** One line saying what the screen is for. Omitted where the title already says it. */
  readonly subtitle = input<string | undefined>(undefined);

  /** Suppresses this component's header so the page can render its own. */
  readonly bare = input(false, { transform: (v: unknown) => v === '' || v === true });
}
