import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { ModuleNavComponent, ModuleNavItem, PermissionService } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { INVENTORY_NAV_SECTIONS } from './inventory-nav.data';
import { NavBadgeService } from './nav-badge.service';

/**
 * The inventory sidebar. The links and their sections live in `inventory-nav.data.ts`; this turns
 * them into what `gl-module-nav` renders -- translated, permission-filtered, badged.
 *
 * Badges come from NavBadgeService, one endpoint polled once a minute for the whole app, so a
 * count is current rather than whatever it was at start-up, and the ~30 pages that render this
 * nav do not each fetch anything.
 *
 * Labels are resolved via TranslateService.instant() rather than the `| translate` pipe --
 * ModuleNavItem (shared with the other apps) takes a plain `label: string`, so the translation has
 * to happen here, in the `computed`, which re-runs whenever `currentLang` changes.
 */
@Component({
  selector: 'his-inventory-nav',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ModuleNavComponent],
  template: `
    <gl-module-nav
      [items]="items()"
      [searchPlaceholder]="searchText().placeholder"
      [noResultsLabel]="searchText().noResults"
      [clearLabel]="searchText().clear"
    />
  `,
})
export class InventoryNavComponent {
  private readonly badges = inject(NavBadgeService);
  private readonly translate = inject(TranslateService);
  private readonly permissionService = inject(PermissionService);

  protected readonly searchText = computed(() => {
    this.translate.currentLang();
    return {
      placeholder: this.translate.instant('nav.searchPlaceholder'),
      noResults: this.translate.instant('nav.noResults'),
      clear: this.translate.instant('nav.clearSearch'),
    };
  });

  protected readonly items = computed<ModuleNavItem[]>(() => {
    this.translate.currentLang();
    this.badges.counts();

    // A section is filtered as a unit: the heading lands on whichever of its entries survives
    // first, and a section whose entries are all hidden renders no heading at all. A section with
    // no `groupKey` stays headingless, which gl-module-nav renders above the collapsible sections.
    return INVENTORY_NAV_SECTIONS.flatMap((section) => {
      const visible = section.items.filter((item) => this.permissionService.hasPermission(item.permission));
      const groupKey = section.groupKey;

      return visible.map((item, index) => ({
        label: this.translate.instant(item.key),
        icon: item.icon,
        routerLink: item.routerLink,
        group: index === 0 && groupKey ? this.translate.instant(groupKey) : undefined,
        badge: item.badge ? this.badges.badge(item.badge) : undefined,
      }));
    });
  });

  constructor() {
    this.badges.ensurePolling();
  }
}
