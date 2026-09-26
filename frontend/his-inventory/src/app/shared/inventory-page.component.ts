import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { AppShellLayoutComponent, DensityService, FacilityContextComponent, SCAN_TERMINATORS, isScanTerminator } from '@greenland/his-shared';
import { InventoryNavComponent } from './inventory-nav.component';
import { FacilityContextReloadService } from './facility-context-reload.service';
import { ScannerModeService } from '../scanner/scanner-mode.service';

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
  imports: [AppShellLayoutComponent, FacilityContextComponent, InventoryNavComponent, ButtonModule, TranslatePipe],
  template: `
    <!-- The shell's own theme toggle, opted into per app. Inventory carried its own until the
         shared ThemeService arrived from main: both wrote data-theme and both used the
         'gl-theme' key, so they fought over one preference. One service, one control. -->
    <gl-app-shell-layout [showThemeToggle]="true">
      <!-- no-print: the sidebar is navigation, and a printed page has nowhere to navigate to.
           Several pages print (receipts, count sheets, purchase orders) and each had set this
           itself; putting it here means a new printable page gets it without having to know. -->
      <div gl-sidebar-nav class="no-print">
        <!-- Above the nav, once per module: the site a cross-facility user is working in, or the
             one a restricted user is scoped to. Every list, report and badge below follows it. -->
        <gl-facility-context
          [label]="'facilityContext.label' | translate"
          [allLabel]="'facilityContext.all' | translate"
          [scopedLabel]="'facilityContext.scoped' | translate"
        />
        <!-- Beside the facility context, once per module: whether this device is a handheld. When
             on, opening a purchase order, pick list or cycle count lands on its scanner page. -->
        <button
          type="button"
          class="inventory-scanner-toggle"
          [class.inventory-scanner-toggle--on]="scannerMode.enabled()"
          [attr.aria-pressed]="scannerMode.enabled()"
          (click)="scannerMode.toggle()"
        >
          <i class="pi pi-barcode" aria-hidden="true"></i>
          <span>{{ 'scanner.modeToggle' | translate }}</span>
          <span class="inventory-scanner-toggle__state">{{ (scannerMode.enabled() ? 'scanner.modeOn' : 'scanner.modeOff') | translate }}</span>
        </button>
        <!-- Under the toggle while it is on: how this device's wedge ends a code (HIS-050). A Zebra
             or Honeywell default profile sends Tab; "either" takes Enter and Tab; "silence" is for a
             wedge with no suffix at all. The device's setting, kept beside the flag. -->
        @if (scannerMode.enabled()) {
          <label class="inventory-scanner-terminator">
            <span>{{ 'scanner.terminator.label' | translate }}</span>
            <select
              class="inventory-scanner-terminator__select"
              [value]="scannerMode.terminator()"
              (change)="onTerminatorChange($event)"
            >
              @for (option of terminators; track option) {
                <option [value]="option" [selected]="option === scannerMode.terminator()">{{ 'scanner.terminator.' + option | translate }}</option>
              }
            </select>
          </label>
        }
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
  /** Exposed to the template so the header can offer the row-density toggle -- the shared service (HIS-070), the same one the shell's control drives. */
  protected readonly density = inject(DensityService);

  /** Exposed so the sidebar can offer the handheld toggle. */
  protected readonly scannerMode = inject(ScannerModeService);
  protected readonly terminators = SCAN_TERMINATORS;

  protected onTerminatorChange(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    if (isScanTerminator(value)) {
      this.scannerMode.setTerminator(value);
    }
  }

  // Injected for its side effect: a facility change re-enters the current route.
  private readonly facilityReload = inject(FacilityContextReloadService);

  constructor() {
    this.facilityReload.ensureWatching();
  }

  /** Not required: a `bare` page supplies its own heading from data that has yet to load. */
  readonly title = input<string>('');

  /** One line saying what the screen is for. Omitted where the title already says it. */
  readonly subtitle = input<string | undefined>(undefined);

  /** Suppresses this component's header so the page can render its own. */
  readonly bare = input(false, { transform: (v: unknown) => v === '' || v === true });
}
